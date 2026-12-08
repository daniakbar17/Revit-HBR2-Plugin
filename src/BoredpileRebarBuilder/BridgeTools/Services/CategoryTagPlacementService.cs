using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using BoredpileRebarBuilder.BridgeTools.Geometry;
using BoredpileRebarBuilder.BridgeTools.Models;

namespace BoredpileRebarBuilder.BridgeTools.Services;

/// <summary>
/// Places plain category tags (e.g. Rebar Bar tags) on clean rails around the concrete host.
/// Handles anti-crossing ordering, true rendered bounding-box collision resolution and
/// orthogonal leader elbows.
/// </summary>
public sealed class CategoryTagPlacementService
{
    /// <summary>Paper-space fallback tag size used when Revit returns no bounding box (mm).</summary>
    private const double FallbackWidthMm = 12.0;
    private const double FallbackHeightMm = 4.0;

    /// <summary>Fraction of the distance from the host edge to the tag head where the elbow sits.</summary>
    private const double ElbowFraction = 0.5;

    /// <summary>Bounds the summary dialog when a whole view of bars cannot be tagged.</summary>
    private const int MaxWarnings = 40;

    /// <summary>How many bar subelements are probed before the element reference is tried.</summary>
    private const int MaxSubelementAttempts = 6;

    /// <summary>How many view-visible geometry references are probed as a last resort.</summary>
    private const int MaxGeometryReferenceAttempts = 3;

    /// <summary>Safety cap while walking geometry, so a dense solid is never fully enumerated.</summary>
    private const int MaxCollectedGeometryReferences = 12;

    private readonly record struct TagReference(Reference Reference, string Source);

    private readonly record struct TagCreation(IndependentTag? Tag, Reference? Reference, string Failure);

    private readonly record struct CreatedTag(RebarCandidate Candidate, IndependentTag Tag, Reference? Reference);

    public void PlaceCategoryTags(
        Document doc,
        View view,
        ViewPlaneProjection projection,
        OccupiedMap2D occupiedMap,
        IReadOnlyList<RebarCandidate> candidates,
        TaggingOptions options,
        TaggingResult result)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(projection);
        ArgumentNullException.ThrowIfNull(occupiedMap);
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(result);

        if (candidates.Count == 0) return;

        if (options.TagTypeIdValue <= 0)
        {
            result.Errors.Add("No category tag type is selected (TagTypeIdValue is invalid).");
            return;
        }

        ElementId tagTypeId = new(options.TagTypeIdValue);

        double hostOffset = projection.MmToModelFeet(options.HostOffsetMm);
        double gap = projection.MmToModelFeet(options.TagSpacingMm);
        double tierStep = projection.MmToModelFeet(options.TierStepMm);
        double fallbackWidth = projection.MmToModelFeet(FallbackWidthMm);
        double fallbackHeight = projection.MmToModelFeet(FallbackHeightMm);

        bool outsideRails = options.PlacementMode == PlacementMode.OutsideHostRails;
        bool avoidHostZones = options.AvoidConcreteHostInterior && outsideRails;
        bool addLeader = options.LeaderStyle != LeaderStyle.NoLeader;

        // One batch per (host, rail side) so tags can be ordered top-to-bottom / left-to-right
        // without crossing their leaders.
        var groups = candidates
            .Where(c => c.Element is { IsValidObject: true })
            .GroupBy(c => (HostKey: c.HostId.Value, c.AssignedSide));

        foreach (var group in groups)
        {
            RailSide side = group.Key.AssignedSide;
            var ordered = group.ToList();
            SortForRail(ordered, side);

            var created = new List<CreatedTag>(ordered.Count);

            foreach (RebarCandidate candidate in ordered)
            {
                try
                {
                    var (desiredU, desiredV) = ComputeDesiredHeadPosition(candidate, hostOffset, outsideRails);

                    XYZ headPoint = projection.Unproject(desiredU, desiredV, candidate.AnchorDepth);

                    // Per Revit 2027 documentation: with a leader, Create expects the
                    // leader END point (the end attached to the bar), not the tag head.
                    // Passing the far-away head point is one of the documented causes of
                    // "The reference can not be tagged".
                    XYZ createPoint = addLeader ? candidate.AnchorPoint3D : headPoint;

                    TagCreation creation = CreateTagForCandidate(
                        doc,
                        view,
                        tagTypeId,
                        candidate,
                        createPoint,
                        addLeader,
                        result);

                    if (creation.Tag is null)
                    {
                        result.FailedCount++;
                        AddWarning(
                            result,
                            $"Failed to create tag for element {candidate.ElementId.Value}: {creation.Failure}");
                        continue;
                    }

                    created.Add(new CreatedTag(candidate, creation.Tag, creation.Reference));
                }
                catch (Exception ex)
                {
                    result.FailedCount++;
                    AddWarning(
                        result,
                        $"Failed to create tag for element {candidate.ElementId.Value}: {CompactMessage(ex)}");
                }
            }

            if (created.Count == 0) continue;

            // Measure the true rendered size of the freshly created tags.
            try
            {
                doc.Regenerate();
            }
            catch
            {
                // Non fatal: bounding boxes may still be readable and the fallback size is used otherwise.
            }

            foreach (CreatedTag entry in created)
            {
                try
                {
                    IndependentTag tag = entry.Tag;
                    RebarCandidate candidate = entry.Candidate;

                    if (!tag.IsValidObject)
                    {
                        result.FailedCount++;
                        AddWarning(
                            result,
                            $"Tag for element {candidate.ElementId.Value} became invalid before it could be positioned.");
                        continue;
                    }

                    var (desiredU, desiredV) = ComputeDesiredHeadPosition(candidate, hostOffset, outsideRails);

                    Rect2D measured = projection.ProjectBoundingBox(SafeBoundingBox(tag, view));
                    bool measuredOk = measured.IsValid && measured.Width >= 1e-6 && measured.Height >= 1e-6;
                    if (!measuredOk)
                    {
                        measured = Rect2D.FromCenter(desiredU, desiredV, fallbackWidth, fallbackHeight);
                    }

                    double width = Math.Max(measured.Width, 1e-6);
                    double height = Math.Max(measured.Height, 1e-6);

                    // Revit grows a tag's rendered box away from its head (text justification,
                    // leader side), so the head is normally NOT the centre of the box. Work in
                    // box-centre space and convert back, otherwise a left/right justified rebar
                    // tag is probed half a tag width away from where it really lands and can be
                    // pushed into the concrete or onto a neighbouring tag.
                    double boxOffsetU = 0.0;
                    double boxOffsetV = 0.0;
                    if (measuredOk)
                    {
                        var (headU, headV, _) = projection.Project(tag.TagHeadPosition);
                        boxOffsetU = measured.CenterU - headU;
                        boxOffsetV = measured.CenterV - headV;
                    }

                    double finalCenterU;
                    double finalCenterV;

                    if (outsideRails && candidate.HostBox2D.IsValid)
                    {
                        (double U, double V) rail = occupiedMap.FindRailPosition(
                            desiredU + boxOffsetU,
                            desiredV + boxOffsetV,
                            width,
                            height,
                            candidate.AssignedSide,
                            gap,
                            tierStep,
                            avoidHostZones);
                        finalCenterU = rail.U;
                        finalCenterV = rail.V;
                    }
                    else
                    {
                        (double U, double V) local = occupiedMap.FindLocalOffsetPosition(
                            candidate.AnchorU + boxOffsetU,
                            candidate.AnchorV + boxOffsetV,
                            width,
                            height,
                            hostOffset,
                            gap,
                            tierStep,
                            false);
                        finalCenterU = local.U;
                        finalCenterV = local.V;
                    }

                    double finalU = finalCenterU - boxOffsetU;
                    double finalV = finalCenterV - boxOffsetV;

                    tag.TagHeadPosition = projection.Unproject(finalU, finalV, candidate.AnchorDepth);

                    // Leaders must reference the exact reference the tag was created with
                    // (a bar subelement in Revit 2023+), not a fresh element reference.
                    ConfigureLeader(tag, entry.Reference, candidate, options, projection, finalU, finalV);

                    // Register the rendered rectangle translated from its measured position
                    // to the resolved box-centre position.
                    occupiedMap.AddObstacle(measured.Translate(
                        finalCenterU - measured.CenterU,
                        finalCenterV - measured.CenterV));

                    result.CategoryTagsCreated++;
                }
                catch (Exception ex)
                {
                    result.FailedCount++;
                    AddWarning(
                        result,
                        $"Failed to position tag for element {entry.Candidate.ElementId.Value}: {CompactMessage(ex)}");
                }
            }
        }
    }

    /// <summary>
    /// Creates a tag for one candidate with every documented reference strategy.
    /// Revit 2023+ tags a single bar (a subelement) of a rebar set, so
    /// <c>new Reference(rebar)</c> alone is rejected with
    /// "The reference can not be tagged".
    /// </summary>
    private static TagCreation CreateTagForCandidate(
        Document doc,
        View view,
        ElementId tagTypeId,
        RebarCandidate candidate,
        XYZ createPoint,
        bool addLeader,
        TaggingResult result)
    {
        FamilySymbol? symbol = doc.GetElement(tagTypeId) as FamilySymbol;
        if (symbol is null)
        {
            return new TagCreation(
                null,
                null,
                $"tag type {tagTypeId.Value} is not a loaded FamilySymbol.");
        }

        EnsureSymbolActive(doc, symbol);

        List<TagReference> references = CollectTagReferences(doc, view, candidate);
        if (references.Count == 0)
        {
            return new TagCreation(
                null,
                null,
                "no taggable reference could be built. " +
                DescribeContext(candidate, view, symbol));
        }

        var attempts = new List<string>();

        foreach (TagReference reference in references)
        {
            if (TryCreateTag(doc, view, tagTypeId, reference, addLeader, createPoint, out IndependentTag? tag, out string reason))
            {
                return new TagCreation(tag, reference.Reference, string.Empty);
            }

            attempts.Add($"{reference.Source}: {reason}");

            // Some element states accept only the category based overload (Revit then
            // resolves a valid tag type for the reference and we change it to the
            // type the user selected).
            if (TryCreateCategoryTagThenChangeType(
                    doc,
                    view,
                    tagTypeId,
                    reference,
                    addLeader,
                    createPoint,
                    result,
                    candidate,
                    out tag,
                    out reason))
            {
                return new TagCreation(tag, reference.Reference, string.Empty);
            }

            attempts.Add($"{reference.Source} (TagMode.TM_ADDBY_CATEGORY): {reason}");
        }

        string firstFailure = attempts.Count > 0 ? attempts[0] : "no attempt was made";
        return new TagCreation(
            null,
            null,
            $"{DescribeContext(candidate, view, symbol)}. Tried {attempts.Count} reference(s); first failure: {firstFailure}");
    }

    private static bool TryCreateTag(
        Document doc,
        View view,
        ElementId tagTypeId,
        TagReference reference,
        bool addLeader,
        XYZ createPoint,
        out IndependentTag? tag,
        out string reason)
    {
        try
        {
            tag = IndependentTag.Create(
                doc,
                tagTypeId,
                view.Id,
                reference.Reference,
                addLeader,
                TagOrientation.Horizontal,
                createPoint);

            if (tag is null)
            {
                reason = "Revit returned null.";
                return false;
            }

            reason = string.Empty;
            return true;
        }
        catch (Exception ex)
        {
            tag = null;
            reason = CompactMessage(ex);
            return false;
        }
    }

    private static bool TryCreateCategoryTagThenChangeType(
        Document doc,
        View view,
        ElementId tagTypeId,
        TagReference reference,
        bool addLeader,
        XYZ createPoint,
        TaggingResult result,
        RebarCandidate candidate,
        out IndependentTag? tag,
        out string reason)
    {
        IndependentTag? created;

        try
        {
            created = IndependentTag.Create(
                doc,
                view.Id,
                reference.Reference,
                addLeader,
                TagMode.TM_ADDBY_CATEGORY,
                TagOrientation.Horizontal,
                createPoint);
        }
        catch (Exception ex)
        {
            tag = null;
            reason = CompactMessage(ex);
            return false;
        }

        if (created is null)
        {
            tag = null;
            reason = "Revit returned null.";
            return false;
        }

        try
        {
            ElementId changedId = created.ChangeTypeId(tagTypeId);
            if (changedId != ElementId.InvalidElementId)
            {
                created = doc.GetElement(changedId) as IndependentTag ?? created;
            }

            tag = created;
            reason = string.Empty;
            return true;
        }
        catch (Exception ex)
        {
            // The tag exists with Revit's default rebar tag type, but the type the
            // user selected could not be applied. Keep the tag (a tag is still
            // better than none) and surface the reason in the summary.
            AddWarning(
                result,
                $"Tag for element {candidate.ElementId.Value} was created with the default rebar tag type " +
                $"because the selected tag type could not be applied: {CompactMessage(ex)}");

            tag = created;
            reason = string.Empty;
            return true;
        }
    }

    private static void EnsureSymbolActive(Document doc, FamilySymbol symbol)
    {
        try
        {
            if (symbol.IsActive)
            {
                return;
            }

            // An inactive symbol has no geometry; Revit needs an active tag symbol
            // before it can place a tag with it.
            symbol.Activate();
            doc.Regenerate();
        }
        catch
        {
            // Activation failures are reported by the creation attempt below.
        }
    }

    /// <summary>
    /// Builds the ordered list of references to try: visible bar subelements first
    /// (the supported route since Revit 2023), then the rebar element itself, then
    /// view-visible geometry references.
    /// </summary>
    private static List<TagReference> CollectTagReferences(Document doc, View view, RebarCandidate candidate)
    {
        Element element = candidate.Element;
        var references = new List<TagReference>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (TagReference reference in CollectBarSubelementReferences(element, view, candidate.AnchorPoint3D))
        {
            if (references.Count >= MaxSubelementAttempts)
            {
                break;
            }

            if (seen.Add(ReferenceKey(doc, reference.Reference)))
            {
                references.Add(reference);
            }
        }

        Reference? elementReference = TryCreateElementReference(element);
        if (elementReference is not null && seen.Add(ReferenceKey(doc, elementReference)))
        {
            references.Add(new TagReference(elementReference, "rebar element reference"));
        }

        int referenceBudget = MaxSubelementAttempts + MaxGeometryReferenceAttempts + 1;
        foreach (TagReference reference in CollectGeometryReferences(element, view))
        {
            if (references.Count >= referenceBudget)
            {
                break;
            }

            if (seen.Add(ReferenceKey(doc, reference.Reference)))
            {
                references.Add(reference);
            }
        }

        return references;
    }

    /// <summary>
    /// Returns the bar subelements of a rebar set, nearest to the tag anchor first and
    /// bars hidden in the view last, so the shortest possible leader is produced.
    /// </summary>
    private static List<TagReference> CollectBarSubelementReferences(Element element, View view, XYZ anchorPoint)
    {
        if (element is not Rebar && element is not RebarInSystem)
        {
            return [];
        }

        IList<Subelement> subelements;
        try
        {
            subelements = element.GetSubelements();
        }
        catch
        {
            return [];
        }

        if (subelements is null || subelements.Count == 0)
        {
            return [];
        }

        var scored = new List<(TagReference Reference, double Distance)>(subelements.Count);

        foreach (Subelement subelement in subelements)
        {
            try
            {
                Reference? reference = subelement.GetReference();
                if (reference is null)
                {
                    continue;
                }

                BoundingBoxXYZ? bounds = null;
                try
                {
                    bounds = subelement.GetBoundingBox(view);
                }
                catch
                {
                    // Not every subelement supports view bounds; treat as unknown.
                }

                // Bars hidden in this view report no bounds; they are probed last so a
                // visible bar is preferred but a fully hidden set still gets a diagnosis.
                double distance = bounds is null
                    ? double.MaxValue
                    : BoundsCenter(bounds).DistanceTo(anchorPoint);

                string source = bounds is null
                    ? $"bar subelement {subelement.UniqueId} (not visible in view)"
                    : $"bar subelement {subelement.UniqueId}";

                scored.Add((new TagReference(reference, source), distance));
            }
            catch
            {
                // A malformed subelement must not stop the scan.
            }
        }

        scored.Sort((left, right) => left.Distance.CompareTo(right.Distance));

        var references = new List<TagReference>(scored.Count);
        foreach ((TagReference reference, _) in scored)
        {
            references.Add(reference);
        }

        return references;
    }

    /// <summary>
    /// Extracts real, view-visible geometry references (curves, edges, faces) as a last
    /// resort when neither a bar subelement nor the element itself can be tagged.
    /// </summary>
    private static List<TagReference> CollectGeometryReferences(Element element, View view)
    {
        var linear = new List<TagReference>();
        var surfaces = new List<TagReference>();

        try
        {
            var options = new Options
            {
                View = view,
                ComputeReferences = true,
                IncludeNonVisibleObjects = false
            };

            GeometryElement? geometry = element.get_Geometry(options);
            if (geometry is not null)
            {
                CollectGeometryReferences(geometry, linear, surfaces, depth: 0);
            }
        }
        catch
        {
            // Geometry extraction is a best-effort fallback.
        }

        // Linear references (bar curves and edges) are preferred over faces.
        linear.AddRange(surfaces);

        if (linear.Count > MaxGeometryReferenceAttempts)
        {
            linear.RemoveRange(MaxGeometryReferenceAttempts, linear.Count - MaxGeometryReferenceAttempts);
        }

        return linear;
    }

    private static void CollectGeometryReferences(
        GeometryElement geometry,
        List<TagReference> linear,
        List<TagReference> surfaces,
        int depth)
    {
        if (depth > 2)
        {
            return;
        }

        foreach (GeometryObject geometryObject in geometry)
        {
            if (linear.Count >= MaxCollectedGeometryReferences)
            {
                return;
            }

            try
            {
                switch (geometryObject)
                {
                    case Solid solid:
                        foreach (Edge edge in solid.Edges)
                        {
                            if (linear.Count >= MaxCollectedGeometryReferences) return;
                            if (edge.Reference is not null)
                            {
                                linear.Add(new TagReference(edge.Reference, "solid edge reference"));
                            }
                        }

                        foreach (Face face in solid.Faces)
                        {
                            if (surfaces.Count >= MaxCollectedGeometryReferences) return;
                            if (face.Reference is not null)
                            {
                                surfaces.Add(new TagReference(face.Reference, "solid face reference"));
                            }
                        }

                        break;

                    case Curve curve:
                        if (curve.Reference is not null)
                        {
                            linear.Add(new TagReference(curve.Reference, "curve reference"));
                        }

                        break;

                    case GeometryInstance instance:
                        CollectGeometryReferences(instance.GetInstanceGeometry(), linear, surfaces, depth + 1);
                        break;
                }
            }
            catch
            {
                // Some geometry objects do not expose references in every view type.
            }
        }
    }

    private static Reference? TryCreateElementReference(Element element)
    {
        try
        {
            return new Reference(element);
        }
        catch
        {
            return null;
        }
    }

    private static string ReferenceKey(Document doc, Reference reference)
    {
        try
        {
            return reference.ConvertToStableRepresentation(doc);
        }
        catch
        {
            return $"{reference.ElementId.Value}:{reference.ElementReferenceType}";
        }
    }

    private static XYZ BoundsCenter(BoundingBoxXYZ bounds)
    {
        Transform transform = bounds.Transform ?? Transform.Identity;
        return transform.OfPoint(bounds.Min.Add(bounds.Max).Multiply(0.5));
    }

    /// <summary>
    /// Rich diagnostic context so a genuinely untaggable element is explainable from
    /// the summary instead of a bare Revit exception.
    /// </summary>
    private static string DescribeContext(RebarCandidate candidate, View view, FamilySymbol symbol)
    {
        Element element = candidate.Element;

        string elementType = element switch
        {
            Rebar => "Rebar",
            RebarInSystem => "RebarInSystem",
            _ => element.GetType().Name
        };

        string categoryName = element.Category?.Name ?? "no category";
        string hostText = candidate.HostId == ElementId.InvalidElementId
            ? "no host"
            : $"host {candidate.HostId.Value}";

        string symbolText = $"tag symbol '{symbol.FamilyName} : {symbol.Name}' " +
                            $"(category {symbol.Category?.Name ?? "none"}, active: {SafeIsActive(symbol)})";

        string viewText = $"{view.ViewType} view '{view.Name}'";
        string ownershipText = DescribeOwnership(element);

        return $"element is {elementType} (category {categoryName}, {hostText}, " +
               $"{candidate.BarCount} bar position(s), {DescribeBarVisibility(element, view)}, " +
               $"{DescribeSubelements(element)}{ownershipText}), {symbolText}, {viewText}";
    }

    private static string DescribeOwnership(Element element)
    {
        try
        {
            var parts = new List<string>(2);

            if (element.GroupId != ElementId.InvalidElementId)
            {
                parts.Add($"grouped (group {element.GroupId.Value})");
            }

            if (element.AssemblyInstanceId != ElementId.InvalidElementId)
            {
                parts.Add($"in assembly {element.AssemblyInstanceId.Value}");
            }

            return parts.Count == 0 ? string.Empty : ", " + string.Join(", ", parts);
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string DescribeBarVisibility(Element element, View view)
    {
        try
        {
            int barCount = element switch
            {
                Rebar rebar => rebar.NumberOfBarPositions,
                RebarInSystem rebarInSystem => rebarInSystem.NumberOfBarPositions,
                _ => 0
            };

            if (barCount <= 0)
            {
                return "bar count unknown";
            }

            int hidden = 0;
            for (int barIndex = 0; barIndex < barCount; barIndex++)
            {
                bool isHidden = element switch
                {
                    Rebar rebar => rebar.IsBarHidden(view, barIndex),
                    RebarInSystem rebarInSystem => rebarInSystem.IsBarHidden(view, barIndex),
                    _ => false
                };

                if (isHidden)
                {
                    hidden++;
                }
            }

            return $"{hidden}/{barCount} bar(s) hidden in view";
        }
        catch
        {
            return "bar visibility unknown";
        }
    }

    private static string DescribeSubelements(Element element)
    {
        try
        {
            return $"{element.GetSubelements().Count} subelement(s)";
        }
        catch
        {
            return "subelements unknown";
        }
    }

    private static bool SafeIsActive(FamilySymbol symbol)
    {
        try
        {
            return symbol.IsActive;
        }
        catch
        {
            return false;
        }
    }

    private static void AddWarning(TaggingResult result, string message)
    {
        if (result.Warnings.Count < MaxWarnings)
        {
            result.Warnings.Add(message);
        }
    }

    private static string CompactMessage(Exception exception)
    {
        string message = exception.Message.ReplaceLineEndings(" ").Trim();
        return message.Length <= 240 ? message : message[..240];
    }

    /// <summary>
    /// Anti-crossing order: horizontal rails go left-to-right, vertical rails top-to-bottom.
    /// </summary>
    private static void SortForRail(List<RebarCandidate> candidates, RailSide side)
    {
        if (side is RailSide.Top or RailSide.Bottom)
        {
            candidates.Sort((a, b) => a.AnchorU.CompareTo(b.AnchorU));
        }
        else
        {
            candidates.Sort((a, b) => b.AnchorV.CompareTo(a.AnchorV));
        }
    }

    private static (double U, double V) ComputeDesiredHeadPosition(
        RebarCandidate candidate,
        double hostOffset,
        bool outsideRails)
    {
        if (outsideRails && candidate.HostBox2D.IsValid)
        {
            return candidate.AssignedSide switch
            {
                RailSide.Top => (candidate.AnchorU, candidate.HostBox2D.MaxV + hostOffset),
                RailSide.Bottom => (candidate.AnchorU, candidate.HostBox2D.MinV - hostOffset),
                RailSide.Left => (candidate.HostBox2D.MinU - hostOffset, candidate.AnchorV),
                RailSide.Right => (candidate.HostBox2D.MaxU + hostOffset, candidate.AnchorV),
                _ => (candidate.AnchorU, candidate.AnchorV)
            };
        }

        // Local paper-space offset from the bar anchor, pushed outward on the assigned rail side.
        return candidate.AssignedSide switch
        {
            RailSide.Top => (candidate.AnchorU, candidate.AnchorV + hostOffset),
            RailSide.Bottom => (candidate.AnchorU, candidate.AnchorV - hostOffset),
            RailSide.Left => (candidate.AnchorU - hostOffset, candidate.AnchorV),
            RailSide.Right => (candidate.AnchorU + hostOffset, candidate.AnchorV),
            _ => (candidate.AnchorU, candidate.AnchorV)
        };
    }

    private static BoundingBoxXYZ? SafeBoundingBox(IndependentTag tag, View view)
    {
        try
        {
            return tag.get_BoundingBox(view);
        }
        catch
        {
            return null;
        }
    }

    private static void ConfigureLeader(
        IndependentTag tag,
        Reference? reference,
        RebarCandidate candidate,
        TaggingOptions options,
        ViewPlaneProjection projection,
        double finalU,
        double finalV)
    {
        if (options.LeaderStyle == LeaderStyle.NoLeader) return;

        try
        {
            tag.LeaderEndCondition = LeaderEndCondition.Free;
        }
        catch
        {
            // Tag type may not support a free leader end; continue with the remaining leader setup.
        }

        if (reference is null)
        {
            return;
        }

        try
        {
            tag.SetLeaderEnd(reference, candidate.AnchorPoint3D);
        }
        catch
        {
            // Leader end could not be attached (e.g. tag already references another element).
        }

        if (options.LeaderStyle != LeaderStyle.OrthogonalElbow) return;

        const double fraction = ElbowFraction;
        double elbowU;
        double elbowV;

        switch (candidate.AssignedSide)
        {
            case RailSide.Left:
            {
                double hostEdge = candidate.HostBox2D.IsValid ? candidate.HostBox2D.MinU : candidate.AnchorU;
                elbowU = hostEdge + (finalU - hostEdge) * fraction;
                elbowV = finalV;
                break;
            }

            case RailSide.Right:
            {
                double hostEdge = candidate.HostBox2D.IsValid ? candidate.HostBox2D.MaxU : candidate.AnchorU;
                elbowU = hostEdge + (finalU - hostEdge) * fraction;
                elbowV = finalV;
                break;
            }

            case RailSide.Top:
            {
                double hostEdge = candidate.HostBox2D.IsValid ? candidate.HostBox2D.MaxV : candidate.AnchorV;
                elbowU = finalU;
                elbowV = hostEdge + (finalV - hostEdge) * fraction;
                break;
            }

            default:
            {
                double hostEdge = candidate.HostBox2D.IsValid ? candidate.HostBox2D.MinV : candidate.AnchorV;
                elbowU = finalU;
                elbowV = hostEdge + (finalV - hostEdge) * fraction;
                break;
            }
        }

        try
        {
            tag.SetLeaderElbow(reference, projection.Unproject(elbowU, elbowV, candidate.AnchorDepth));
        }
        catch
        {
            // Orthogonal elbow is a cosmetic refinement; a failed elbow leaves a straight leader.
        }
    }
}
