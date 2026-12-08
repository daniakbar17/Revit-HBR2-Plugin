using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using Autodesk.Revit.UI;
using BoredpileRebarBuilder.BridgeTools.Geometry;
using BoredpileRebarBuilder.BridgeTools.Models;

namespace BoredpileRebarBuilder.BridgeTools.Services;

/// <summary>
/// Collects rebar elements that can be annotated in a view, resolves their hosts
/// and 2D bounds, and determines whether a Multi-Rebar Annotation can be created.
/// </summary>
public sealed class RebarCollectorService
{
    private const double MinPlanarLength = 1e-4;
    private const double MaxOutOfPlaneComponent = 0.2;
    private const double Epsilon = 1e-9;

    private readonly record struct ProjectedPoint(XYZ Point, double U, double V, double Depth);

    /// <summary>
    /// Returns the element ids of every rebar already tagged in <paramref name="view"/>,
    /// either directly by an <see cref="IndependentTag"/> or through the dimension and
    /// tag children of a <see cref="MultiReferenceAnnotation"/>.
    /// </summary>
    public HashSet<long> CollectAlreadyTaggedRebarIds(Document doc, View view)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(view);

        var tagged = new HashSet<long>();

        foreach (IndependentTag tag in new FilteredElementCollector(doc, view.Id)
                     .OfClass(typeof(IndependentTag))
                     .Cast<IndependentTag>())
        {
            try
            {
                foreach (ElementId id in tag.GetTaggedLocalElementIds())
                {
                    if (id is not null && id != ElementId.InvalidElementId)
                    {
                        tagged.Add(id.Value);
                    }
                }
            }
            catch
            {
                // A malformed or unloaded tag must not stop the whole scan.
            }
        }

        foreach (MultiReferenceAnnotation mra in new FilteredElementCollector(doc, view.Id)
                     .OfClass(typeof(MultiReferenceAnnotation))
                     .Cast<MultiReferenceAnnotation>())
        {
            try
            {
                ElementId tagId = mra.TagId;
                if (tagId != ElementId.InvalidElementId &&
                    doc.GetElement(tagId) is IndependentTag mraTag)
                {
                    foreach (ElementId id in mraTag.GetTaggedLocalElementIds())
                    {
                        if (id is not null && id != ElementId.InvalidElementId)
                        {
                            tagged.Add(id.Value);
                        }
                    }
                }
            }
            catch
            {
                // Continue with the dimension side of the MRA.
            }

            try
            {
                ElementId dimensionId = mra.DimensionId;
                if (dimensionId != ElementId.InvalidElementId &&
                    doc.GetElement(dimensionId) is Dimension dimension)
                {
                    ReferenceArray references = dimension.References;
                    if (references is not null)
                    {
                        foreach (Reference reference in references)
                        {
                            if (reference is null)
                            {
                                continue;
                            }

                            ElementId id = reference.ElementId;
                            if (id != ElementId.InvalidElementId)
                            {
                                tagged.Add(id.Value);
                            }
                        }
                    }
                }
            }
            catch
            {
                // Dimensions without available references are simply skipped.
            }
        }

        return tagged;
    }

    /// <summary>
    /// Returns the Rebar Type ids of every rebar already tagged in <paramref name="view"/>.
    /// Used to avoid annotating a second bar set of a type that is already dimensioned.
    /// </summary>
    public HashSet<long> CollectAlreadyTaggedRebarTypeIds(Document doc, View view)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(view);

        var typeIds = new HashSet<long>();

        foreach (long idValue in CollectAlreadyTaggedRebarIds(doc, view))
        {
            Element? element = doc.GetElement(new ElementId(idValue));
            if (element is null)
            {
                continue;
            }

            try
            {
                ElementId typeId = element.GetTypeId();
                if (typeId is not null && typeId != ElementId.InvalidElementId)
                {
                    typeIds.Add(typeId.Value);
                }
            }
            catch
            {
                // Elements without a queryable type simply do not contribute.
            }
        }

        return typeIds;
    }

    /// <summary>
    /// Seeds <paramref name="occupiedMap"/> with the view-plane bounding boxes of
    /// existing tags, MRAs, text notes and dimensions so new annotations do not
    /// cover them.
    /// </summary>
    public void SeedExistingAnnotations(
        Document doc,
        View view,
        ViewPlaneProjection projection,
        OccupiedMap2D occupiedMap)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(projection);
        ArgumentNullException.ThrowIfNull(occupiedMap);

        SeedBoundingBoxes<IndependentTag>(doc, view, projection, occupiedMap, includeMraChildren: false);
        SeedBoundingBoxes<TextNote>(doc, view, projection, occupiedMap, includeMraChildren: false);
        SeedBoundingBoxes<Dimension>(doc, view, projection, occupiedMap, includeMraChildren: false);
        SeedBoundingBoxes<MultiReferenceAnnotation>(doc, view, projection, occupiedMap, includeMraChildren: true);
    }

    /// <summary>
    /// Collects annotatable rebar for the requested scope and builds a
    /// <see cref="RebarCandidate"/> for each visible, not-yet-tagged bar set.
    /// </summary>
    public (List<RebarCandidate> Candidates, int SkippedAlreadyTagged, int SkippedUnsupported) Collect(
        Document doc,
        UIDocument uiDoc,
        View view,
        ViewPlaneProjection projection,
        TaggingOptions options)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(uiDoc);
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(projection);
        ArgumentNullException.ThrowIfNull(options);

        var candidates = new List<RebarCandidate>();
        int skippedAlreadyTagged = 0;
        int skippedUnsupported = 0;

        HashSet<long> alreadyTagged = options.SkipAlreadyTagged
            ? CollectAlreadyTaggedRebarIds(doc, view)
            : new HashSet<long>();

        HashSet<long>? selectedIds = null;
        HashSet<long>? selectedHostIds = null;

        if (options.Scope is TaggingScope.SelectedRebars or TaggingScope.SelectedHosts)
        {
            selectedIds = uiDoc.Selection.GetElementIds()
                .Where(id => id != ElementId.InvalidElementId)
                .Select(id => id.Value)
                .ToHashSet();

            if (options.Scope == TaggingScope.SelectedHosts)
            {
                selectedHostIds = selectedIds;
            }
        }

        List<Element> elements = CollectScopeElements(doc, view, options, selectedIds);

        MultiReferenceAnnotationType? mraType = null;
        if (options.MraTypeIdValue > 0)
        {
            mraType = doc.GetElement(new ElementId(options.MraTypeIdValue))
                as MultiReferenceAnnotationType;
        }

        var seen = new HashSet<long>();

        foreach (Element element in elements)
        {
            if (element is null || element.Id == ElementId.InvalidElementId)
            {
                continue;
            }

            if (!seen.Add(element.Id.Value))
            {
                continue;
            }

            if (element is RebarInSystem && !options.IncludeRebarInSystem)
            {
                skippedUnsupported++;
                continue;
            }

            if (element is not Rebar && element is not RebarInSystem)
            {
                skippedUnsupported++;
                continue;
            }

            if (options.Scope == TaggingScope.SelectedRebars &&
                selectedIds is not null &&
                !selectedIds.Contains(element.Id.Value))
            {
                continue;
            }

            if (element.IsHidden(view))
            {
                skippedUnsupported++;
                continue;
            }

            BoundingBoxXYZ? viewBounds = element.get_BoundingBox(view);
            if (viewBounds is null)
            {
                skippedUnsupported++;
                continue;
            }

            ElementId hostId = TryGetHostId(element);
            if (selectedHostIds is not null && !selectedHostIds.Contains(hostId.Value))
            {
                continue;
            }

            if (alreadyTagged.Contains(element.Id.Value))
            {
                skippedAlreadyTagged++;
                continue;
            }

            RebarCandidate? candidate = BuildCandidate(
                doc,
                view,
                projection,
                element,
                hostId,
                viewBounds,
                mraType,
                out bool unsupported);

            if (candidate is null)
            {
                if (unsupported)
                {
                    skippedUnsupported++;
                }

                continue;
            }

            candidates.Add(candidate);
        }

        return (candidates, skippedAlreadyTagged, skippedUnsupported);
    }

    private static List<Element> CollectScopeElements(
        Document doc,
        View view,
        TaggingOptions options,
        HashSet<long>? selectedIds)
    {
        var elements = new List<Element>();

        if (options.Scope == TaggingScope.SelectedRebars)
        {
            if (selectedIds is null)
            {
                return elements;
            }

            foreach (long idValue in selectedIds)
            {
                Element? element = doc.GetElement(new ElementId(idValue));
                if (element is Rebar or RebarInSystem)
                {
                    elements.Add(element);
                }
            }

            return elements;
        }

        foreach (Element element in new FilteredElementCollector(doc, view.Id)
                     .OfClass(typeof(Rebar))
                     .WhereElementIsNotElementType())
        {
            elements.Add(element);
        }

        if (options.IncludeRebarInSystem)
        {
            foreach (Element element in new FilteredElementCollector(doc, view.Id)
                         .OfClass(typeof(RebarInSystem))
                         .WhereElementIsNotElementType())
            {
                elements.Add(element);
            }
        }

        return elements;
    }

    private static RebarCandidate? BuildCandidate(
        Document doc,
        View view,
        ViewPlaneProjection projection,
        Element element,
        ElementId hostId,
        BoundingBoxXYZ viewBounds,
        MultiReferenceAnnotationType? mraType,
        out bool unsupported)
    {
        unsupported = false;

        int barCount = Math.Max(1, TryGetBarCount(element));
        List<ProjectedPoint> points = CollectBarPoints(element, barCount, projection);

        Rect2D barBox = Rect2D.Empty;
        foreach (ProjectedPoint point in points)
        {
            barBox = barBox.Union(new Rect2D(point.U, point.V, point.U, point.V));
        }

        if (!barBox.IsValid || (barBox.Width <= Epsilon && barBox.Height <= Epsilon))
        {
            Rect2D fallbackBox = projection.ProjectBoundingBox(viewBounds);
            if (!fallbackBox.IsValid)
            {
                unsupported = true;
                return null;
            }

            barBox = fallbackBox;
        }

        Rect2D hostBox = Rect2D.Empty;
        if (hostId != ElementId.InvalidElementId)
        {
            Element? host = doc.GetElement(hostId);
            BoundingBoxXYZ? hostBounds = host?.get_BoundingBox(view);
            if (hostBounds is not null)
            {
                hostBox = projection.ProjectBoundingBox(hostBounds);
            }
        }

        RailSide side = hostBox.IsValid
            ? PickRailSide(hostBox, barBox.CenterU, barBox.CenterV)
            : RailSide.Top;

        ProjectedPoint anchor = points.Count > 0
            ? PickAnchor(points, side, barBox.CenterU, barBox.CenterV)
            : new ProjectedPoint(
                projection.Unproject(barBox.CenterU, barBox.CenterV),
                barBox.CenterU,
                barBox.CenterV,
                0.0);

        XYZ? distribution = TryGetDistributionVector(element);
        bool distributionInPlane = false;

        double dirU = 0.0;
        double dirV = 0.0;

        if (distribution is not null)
        {
            var (projectedU, projectedV, projectedDepth) = projection.ProjectVector(distribution);
            double planarLength = Math.Sqrt((projectedU * projectedU) + (projectedV * projectedV));

            if (Math.Abs(projectedDepth) < MaxOutOfPlaneComponent && planarLength > MinPlanarLength)
            {
                distributionInPlane = true;
                dirU = projectedU / planarLength;
                dirV = projectedV / planarLength;
            }
        }

        bool isMultiBar = barCount > 1;
        bool canUseMra = isMultiBar &&
                         distributionInPlane &&
                         IsValidMraTarget(
                             doc,
                             view,
                             projection,
                             mraType,
                             element,
                             dirU,
                             dirV,
                             anchor.Point);

        return new RebarCandidate
        {
            Element = element,
            ElementId = element.Id,
            HostId = hostId,
            RebarTypeId = TryGetRebarTypeId(element),
            HostBox2D = hostBox,
            BarBox2D = barBox,
            AnchorU = anchor.U,
            AnchorV = anchor.V,
            AnchorDepth = anchor.Depth,
            AnchorPoint3D = anchor.Point,
            DistributionDirection3D = distribution,
            DistributionDirU = dirU,
            DistributionDirV = dirV,
            BarCount = barCount,
            IsFreeForm = TryIsFreeForm(element),
            CanUseMra = canUseMra,
            AssignedSide = side
        };
    }

    private static List<ProjectedPoint> CollectBarPoints(
        Element element,
        int barCount,
        ViewPlaneProjection projection)
    {
        var points = new List<ProjectedPoint>();
        var seen = new HashSet<int>();

        foreach (int barIndex in SampleBarPositions(barCount))
        {
            if (!seen.Add(barIndex))
            {
                continue;
            }

            IList<Curve>? curves = TryGetCenterlineCurves(element, barIndex);
            if (curves is null)
            {
                continue;
            }

            foreach (Curve curve in curves)
            {
                if (curve is null)
                {
                    continue;
                }

                IList<XYZ> tessellated;
                try
                {
                    tessellated = curve.Tessellate();
                }
                catch
                {
                    continue;
                }

                foreach (XYZ point in tessellated)
                {
                    var (u, v, depth) = projection.Project(point);
                    points.Add(new ProjectedPoint(point, u, v, depth));
                }
            }
        }

        return points;
    }

    private static IList<Curve>? TryGetCenterlineCurves(Element element, int barIndex)
    {
        try
        {
            return element switch
            {
                Rebar rebar => rebar.GetTransformedCenterlineCurves(
                    false,
                    false,
                    false,
                    MultiplanarOption.IncludeAllMultiplanarCurves,
                    barIndex),
                RebarInSystem rebarInSystem => rebarInSystem.GetTransformedCenterlineCurves(
                    false,
                    false,
                    false,
                    barIndex),
                _ => null
            };
        }
        catch
        {
            // Some bar positions (for example removed free-form positions) cannot
            // be evaluated; the remaining positions still describe the set.
            return null;
        }
    }

    private static IEnumerable<int> SampleBarPositions(int barCount)
    {
        if (barCount <= 1)
        {
            yield return 0;
            yield break;
        }

        if (barCount <= 12)
        {
            for (int index = 0; index < barCount; index++)
            {
                yield return index;
            }

            yield break;
        }

        const int sampleCount = 10;
        for (int sample = 0; sample < sampleCount; sample++)
        {
            int index = (int)Math.Round((barCount - 1) * (sample / (double)(sampleCount - 1)));
            yield return Math.Clamp(index, 0, barCount - 1);
        }
    }

    private static bool TryIsFreeForm(Element element)
    {
        try
        {
            return element is Rebar rebar && rebar.IsRebarFreeForm();
        }
        catch
        {
            return false;
        }
    }

    private static int TryGetBarCount(Element element)
    {
        try
        {
            return element switch
            {
                Rebar rebar => rebar.NumberOfBarPositions,
                RebarInSystem rebarInSystem => rebarInSystem.NumberOfBarPositions,
                _ => 1
            };
        }
        catch
        {
            return 1;
        }
    }

    private static ElementId TryGetRebarTypeId(Element element)
    {
        try
        {
            return element.GetTypeId() ?? ElementId.InvalidElementId;
        }
        catch
        {
            return ElementId.InvalidElementId;
        }
    }

    private static ElementId TryGetHostId(Element element)
    {
        try
        {
            return element switch
            {
                Rebar rebar => rebar.GetHostId(),
                RebarInSystem rebarInSystem => rebarInSystem.GetHostId(),
                _ => ElementId.InvalidElementId
            };
        }
        catch
        {
            return ElementId.InvalidElementId;
        }
    }

    private static XYZ? TryGetDistributionVector(Element element)
    {
        Line? path = null;

        try
        {
            path = element switch
            {
                RebarInSystem rebarInSystem => rebarInSystem.GetDistributionPath(),
                Rebar rebar when rebar.IsRebarShapeDriven() => rebar.GetShapeDrivenAccessor().GetDistributionPath(),
                _ => null
            };
        }
        catch
        {
            // Shape driven distribution paths are not available for every bar set
            // (for example bars following varying surfaces); fall back to sampling.
        }

        XYZ? normalized = path is null ? null : Normalize(path.Direction);
        if (normalized is not null)
        {
            return normalized;
        }

        // Shape driven sets whose distribution path failed and RebarInSystem sets
        // both fall back to the first -> last visible bar span.
        return InferBarSetDistribution(element);
    }

    /// <summary>
    /// Infers the bar distribution direction from the span between the first and the
    /// last available bar center. Works for free-form <see cref="Rebar"/> as well as
    /// for <see cref="RebarInSystem"/> sets that expose no distribution path.
    /// </summary>
    private static XYZ? InferBarSetDistribution(Element element)
    {
        try
        {
            int barCount = TryGetBarCount(element);
            if (barCount < 2)
            {
                return null;
            }

            XYZ? first = null;
            XYZ? last = null;
            int firstIndex = -1;
            int lastIndex = -1;

            foreach (int barIndex in SampleBarPositions(barCount))
            {
                XYZ? center = TryGetBarCenter(element, barIndex);
                if (center is null)
                {
                    continue;
                }

                if (first is null)
                {
                    first = center;
                    firstIndex = barIndex;
                }

                last = center;
                lastIndex = barIndex;
            }

            if (first is null || last is null || firstIndex == lastIndex)
            {
                return null;
            }

            XYZ delta = last - first;
            return delta.GetLength() > 1e-6 ? delta.Normalize() : null;
        }
        catch
        {
            return null;
        }
    }

    private static XYZ? TryGetBarCenter(Element element, int barIndex)
    {
        IList<Curve>? curves = TryGetCenterlineCurves(element, barIndex);
        if (curves is null || curves.Count == 0)
        {
            return null;
        }

        XYZ sum = XYZ.Zero;
        int pointCount = 0;

        foreach (Curve curve in curves)
        {
            if (curve is null)
            {
                continue;
            }

            try
            {
                foreach (XYZ point in curve.Tessellate())
                {
                    sum += point;
                    pointCount++;
                }
            }
            catch
            {
                // Ignore a single malformed curve.
            }
        }

        return pointCount > 0 ? sum.Multiply(1.0 / pointCount) : null;
    }

    private static XYZ? Normalize(XYZ? vector)
    {
        if (vector is null)
        {
            return null;
        }

        double length = vector.GetLength();
        return length > 1e-9 ? vector.Multiply(1.0 / length) : null;
    }

    private static RailSide PickRailSide(Rect2D hostBox, double centerU, double centerV)
    {
        if (!hostBox.IsValid)
        {
            return RailSide.Top;
        }

        double distanceToTop = hostBox.MaxV - centerV;
        double distanceToBottom = centerV - hostBox.MinV;
        double distanceToLeft = centerU - hostBox.MinU;
        double distanceToRight = hostBox.MaxU - centerU;

        double minimum = distanceToTop;
        RailSide side = RailSide.Top;

        if (distanceToBottom < minimum)
        {
            minimum = distanceToBottom;
            side = RailSide.Bottom;
        }

        if (distanceToLeft < minimum)
        {
            minimum = distanceToLeft;
            side = RailSide.Left;
        }

        if (distanceToRight < minimum)
        {
            side = RailSide.Right;
        }

        return side;
    }

    private static ProjectedPoint PickAnchor(
        IReadOnlyList<ProjectedPoint> points,
        RailSide side,
        double centerU,
        double centerV)
    {
        ProjectedPoint best = points[0];

        for (int index = 1; index < points.Count; index++)
        {
            if (IsBetterAnchor(points[index], best, side, centerU, centerV))
            {
                best = points[index];
            }
        }

        return best;
    }

    private static bool IsBetterAnchor(
        ProjectedPoint candidate,
        ProjectedPoint current,
        RailSide side,
        double centerU,
        double centerV)
    {
        double primaryCandidate;
        double primaryCurrent;
        double secondaryCandidate;
        double secondaryCurrent;

        switch (side)
        {
            case RailSide.Top:
                primaryCandidate = candidate.V;
                primaryCurrent = current.V;
                secondaryCandidate = -Math.Abs(candidate.U - centerU);
                secondaryCurrent = -Math.Abs(current.U - centerU);
                break;

            case RailSide.Bottom:
                primaryCandidate = -candidate.V;
                primaryCurrent = -current.V;
                secondaryCandidate = -Math.Abs(candidate.U - centerU);
                secondaryCurrent = -Math.Abs(current.U - centerU);
                break;

            case RailSide.Left:
                primaryCandidate = -candidate.U;
                primaryCurrent = -current.U;
                secondaryCandidate = -Math.Abs(candidate.V - centerV);
                secondaryCurrent = -Math.Abs(current.V - centerV);
                break;

            case RailSide.Right:
                primaryCandidate = candidate.U;
                primaryCurrent = current.U;
                secondaryCandidate = -Math.Abs(candidate.V - centerV);
                secondaryCurrent = -Math.Abs(current.V - centerV);
                break;

            default:
                return false;
        }

        if (primaryCandidate > primaryCurrent + Epsilon)
        {
            return true;
        }

        return Math.Abs(primaryCandidate - primaryCurrent) <= Epsilon &&
               secondaryCandidate > secondaryCurrent;
    }

    /// <summary>
    /// Validates a candidate for a Multi-Rebar Annotation in the context of the actual
    /// view. The dimension plane normal must be the view direction and the dimension
    /// line must lie in the view plane; hard-coded world axes made every section or
    /// elevation view fail validation, so no MRA was ever attempted on bridge views.
    /// </summary>
    private static bool IsValidMraTarget(
        Document doc,
        View view,
        ViewPlaneProjection projection,
        MultiReferenceAnnotationType? mraType,
        Element element,
        double dirU,
        double dirV,
        XYZ anchorPoint)
    {
        if (mraType is null || element is null || view is null || projection is null)
        {
            return false;
        }

        if (!IsCategoryAllowedForMra(mraType, element))
        {
            return false;
        }

        SnapToViewAxis(ref dirU, ref dirV);

        XYZ direction = projection.Right
            .Multiply(dirU)
            .Add(projection.Up.Multiply(dirV));

        XYZ? normalizedDirection = Normalize(direction);
        if (normalizedDirection is null)
        {
            return false;
        }

        // DimensionLineDirection and DimensionPlaneNormal must both be unit length
        // and orthogonal to each other or Revit throws.
        XYZ normal = Normalize(view.ViewDirection) ?? projection.Normal;
        XYZ origin = anchorPoint ?? projection.Origin;

        try
        {
            using var mraOptions = new MultiReferenceAnnotationOptions(mraType)
            {
                DimensionLineDirection = normalizedDirection,
                DimensionLineOrigin = origin,
                TagHeadPosition = origin,
                DimensionPlaneNormal = normal
            };

            mraOptions.SetElementsToDimension(new List<ElementId> { element.Id });

            if (!MultiReferenceAnnotation.AreElementsValidForMultiReferenceAnnotation(doc, mraOptions))
            {
                return false;
            }

            return IsViewValidForMra(doc, view, mraOptions);
        }
        catch
        {
            // A validator that rejects this bar geometry must send the candidate to the
            // category tag pass instead of aborting the whole run.
            return false;
        }
    }

    /// <summary>
    /// Snaps a near-axis direction to the exact view axis, matching the direction the
    /// MRA placement pass will use (LinearFixed MRA types require it).
    /// </summary>
    private static void SnapToViewAxis(ref double dirU, ref double dirV)
    {
        double length = Math.Sqrt((dirU * dirU) + (dirV * dirV));
        if (length <= Epsilon)
        {
            dirU = 1.0;
            dirV = 0.0;
            return;
        }

        dirU /= length;
        dirV /= length;

        if (Math.Abs(dirU) >= 0.995)
        {
            dirU = dirU < 0.0 ? -1.0 : 1.0;
            dirV = 0.0;
        }
        else if (Math.Abs(dirV) >= 0.995)
        {
            dirU = 0.0;
            dirV = dirV < 0.0 ? -1.0 : 1.0;
        }
    }

    private static bool IsCategoryAllowedForMra(MultiReferenceAnnotationType mraType, Element element)
    {
        try
        {
            ElementId categoryId = element.Category?.Id ?? ElementId.InvalidElementId;
            if (categoryId == ElementId.InvalidElementId)
            {
                return false;
            }

            return mraType.IsAllowedReferenceCategory(categoryId);
        }
        catch
        {
            // Leave the decision to the geometric validators if the type cannot be queried.
            return true;
        }
    }

    private static bool IsViewValidForMra(
        Document doc,
        View view,
        MultiReferenceAnnotationOptions mraOptions)
    {
        try
        {
            if (!MultiReferenceAnnotation.Is3DViewValidForDimension(doc, view.Id, mraOptions))
            {
                return false;
            }
        }
        catch
        {
            // Optional validator: creation still reports the real error.
        }

        try
        {
            if (!MultiReferenceAnnotation.IsLinearFixedDimensionDirectionValid(doc, view.Id, mraOptions))
            {
                return false;
            }
        }
        catch
        {
            // Optional validator: creation still reports the real error.
        }

        return true;
    }

    private static void SeedBoundingBoxes<T>(
        Document doc,
        View view,
        ViewPlaneProjection projection,
        OccupiedMap2D occupiedMap,
        bool includeMraChildren)
        where T : Element
    {
        foreach (T element in new FilteredElementCollector(doc, view.Id)
                     .OfClass(typeof(T))
                     .WhereElementIsNotElementType()
                     .Cast<T>())
        {
            AddElementBounds(element, view, projection, occupiedMap);

            if (!includeMraChildren || element is not MultiReferenceAnnotation mra)
            {
                continue;
            }

            try
            {
                ElementId tagId = mra.TagId;
                if (tagId != ElementId.InvalidElementId && doc.GetElement(tagId) is Element tag)
                {
                    AddElementBounds(tag, view, projection, occupiedMap);
                }
            }
            catch
            {
                // Optional child bounds only improve spacing quality.
            }

            try
            {
                ElementId dimensionId = mra.DimensionId;
                if (dimensionId != ElementId.InvalidElementId && doc.GetElement(dimensionId) is Element dimension)
                {
                    AddElementBounds(dimension, view, projection, occupiedMap);
                }
            }
            catch
            {
                // Optional child bounds only improve spacing quality.
            }
        }
    }

    private static void AddElementBounds(
        Element element,
        View view,
        ViewPlaneProjection projection,
        OccupiedMap2D occupiedMap)
    {
        try
        {
            BoundingBoxXYZ? bounds = element.get_BoundingBox(view);
            Rect2D rect = projection.ProjectBoundingBox(bounds);
            if (rect.IsValid)
            {
                // Expand by a small paper-space amount so thin dimension lines
                // and single-line leaders still reserve usable space.
                occupiedMap.AddObstacle(rect.Expand(projection.MmToModelFeet(1.0)));
            }
        }
        catch
        {
            // Elements without usable view bounds are ignored.
        }
    }
}
