using Autodesk.Revit.DB;
using BoredpileRebarBuilder.BridgeTools.Geometry;
using BoredpileRebarBuilder.BridgeTools.Models;

namespace BoredpileRebarBuilder.BridgeTools.Services;

/// <summary>
/// Creates Multi-Rebar Annotations (MRA) for candidates collected by
/// <see cref="RebarCollectorService"/>. Candidates that cannot be annotated with
/// an MRA are returned so the caller can fall back to category tags.
/// </summary>
public sealed class MraPlacementService
{
    private const double Epsilon = 1e-9;
    private const int MaxAnnotationWarnings = 25;

    public List<RebarCandidate> PlaceMras(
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

        var fallback = new List<RebarCandidate>();

        if (candidates.Count == 0)
        {
            return fallback;
        }

        MultiReferenceAnnotationType? mraType = null;
        if (options.MraTypeIdValue > 0)
        {
            mraType = doc.GetElement(new ElementId(options.MraTypeIdValue))
                as MultiReferenceAnnotationType;
        }

        if (mraType is null)
        {
            fallback.AddRange(candidates);
            AddWarning(
                result,
                "MRA placement skipped: no valid Multi-Reference Annotation type is selected.");
            return fallback;
        }

        double hostOffset = projection.MmToModelFeet(options.HostOffsetMm);
        double tierStep = projection.MmToModelFeet(options.TierStepMm);
        double tagSpacing = projection.MmToModelFeet(options.TagSpacingMm);

        if (tierStep <= Epsilon)
        {
            tierStep = projection.MmToModelFeet(7.0);
        }

        // Bars of one host can share a rail side while being distributed along
        // different axes (for example a vertical face bar set and a horizontal
        // stirrup set both pushed to the left rail). Averaging those directions
        // produces a diagonal dimension line that is parallel to neither set and
        // is rejected by LinearFixed MRA types, so group by the dominant axis too.
        var groups = candidates
            .Where(candidate => candidate.CanUseMra)
            .GroupBy(candidate => (
                Host: candidate.HostId.Value,
                Side: candidate.AssignedSide,
                Axis: DirectionAxis(candidate)))
            .OrderBy(group => group.Key.Host)
            .ThenBy(group => group.Key.Side)
            .ThenBy(group => group.Key.Axis)
            .ToList();

        foreach (RebarCandidate candidate in candidates)
        {
            if (!candidate.CanUseMra)
            {
                fallback.Add(candidate);
            }
        }

        foreach (var group in groups)
        {
            List<RebarCandidate> ordered = SortGroup(group.ToList(), group.Key.Side);

            Rect2D groupBarBox = Rect2D.Empty;
            Rect2D groupHostBox = Rect2D.Empty;

            foreach (RebarCandidate candidate in ordered)
            {
                groupBarBox = groupBarBox.Union(candidate.BarBox2D);
                if (candidate.HostBox2D.IsValid)
                {
                    groupHostBox = groupHostBox.Union(candidate.HostBox2D);
                }
            }

            if (!groupBarBox.IsValid)
            {
                fallback.AddRange(ordered);
                AddWarning(
                    result,
                    $"MRA placement skipped for host {group.Key.Host}: no valid bar bounds.");
                continue;
            }

            double depth = AverageAnchorDepth(ordered);
            (double directionU, double directionV) = ResolveDirection(ordered, group.Key.Side);

            int tier = 0;

            foreach (RebarCandidate candidate in ordered)
            {
                try
                {
                    bool created = PlaceOne(
                        doc,
                        view,
                        projection,
                        occupiedMap,
                        candidate,
                        group.Key.Side,
                        directionU,
                        directionV,
                        groupBarBox,
                        groupHostBox,
                        mraType,
                        options,
                        hostOffset,
                        tierStep,
                        tagSpacing,
                        depth,
                        tier);

                    if (created)
                    {
                        result.MraCreated++;
                        tier++;
                    }
                    else
                    {
                        fallback.Add(candidate);
                        AddWarning(
                            result,
                            $"MRA could not be created for rebar {candidate.ElementId.Value} " +
                            $"({group.Key.Side}); falling back to a category tag.");
                    }
                }
                catch (Exception exception)
                {
                    fallback.Add(candidate);
                    AddWarning(
                        result,
                        $"MRA failed for rebar {candidate.ElementId.Value} " +
                        $"({group.Key.Side}): {CompactMessage(exception)}");
                }
            }
        }

        return fallback;
    }

    private static bool PlaceOne(
        Document doc,
        View view,
        ViewPlaneProjection projection,
        OccupiedMap2D occupiedMap,
        RebarCandidate candidate,
        RailSide side,
        double directionU,
        double directionV,
        Rect2D groupBarBox,
        Rect2D groupHostBox,
        MultiReferenceAnnotationType mraType,
        TaggingOptions options,
        double hostOffset,
        double tierStep,
        double tagSpacing,
        double depth,
        int tier)
    {
        (double normalU, double normalV) = ResolveOutwardNormal(side, directionU, directionV);

        bool outsideHostRails = options.PlacementMode == PlacementMode.OutsideHostRails;

        // A rail can only push a dimension line outward when the line is
        // perpendicular to that rail. If the rebar distribution runs parallel to
        // the assigned rail (for example vertical bars near a left edge), keep
        // the dimension line on the bar set instead of jumping to the far host
        // edge and creating very long extension lines.
        bool railCanOffset = side switch
        {
            RailSide.Top or RailSide.Bottom => Math.Abs(directionV) < 0.5,
            RailSide.Left or RailSide.Right => Math.Abs(directionU) < 0.5,
            _ => true
        };

        bool useHostOutline = outsideHostRails && railCanOffset;

        // Outside-host mode stacks against the whole host outline, while plan
        // mode and parallel rail cases stay close to the rebar set being annotated.
        Rect2D supportBox = useHostOutline
            ? (groupHostBox.IsValid ? groupHostBox.Union(groupBarBox) : groupBarBox)
            : (candidate.BarBox2D.IsValid ? candidate.BarBox2D : groupBarBox);

        double centerU = useHostOutline ? groupBarBox.CenterU : supportBox.CenterU;
        double centerV = useHostOutline ? groupBarBox.CenterV : supportBox.CenterV;

        double support = double.NegativeInfinity;
        foreach ((double cornerU, double cornerV) in Corners(supportBox))
        {
            support = Math.Max(support, (cornerU * normalU) + (cornerV * normalV));
        }

        if (!double.IsFinite(support))
        {
            return false;
        }

        double currentSupport = (centerU * normalU) + (centerV * normalV);
        double outwardDistance = support - currentSupport + hostOffset + (tier * tierStep);

        double baseOriginU = centerU + (normalU * outwardDistance);
        double baseOriginV = centerV + (normalV * outwardDistance);

        double minAlong = double.PositiveInfinity;
        double maxAlong = double.NegativeInfinity;

        foreach ((double cornerU, double cornerV) in Corners(candidate.BarBox2D))
        {
            double along = ((cornerU - baseOriginU) * directionU) +
                           ((cornerV - baseOriginV) * directionV);
            minAlong = Math.Min(minAlong, along);
            maxAlong = Math.Max(maxAlong, along);
        }

        if (!double.IsFinite(minAlong) || !double.IsFinite(maxAlong))
        {
            double along = ((candidate.AnchorU - baseOriginU) * directionU) +
                           ((candidate.AnchorV - baseOriginV) * directionV);
            minAlong = along;
            maxAlong = along;
        }

        double annotationBox = Math.Max(tierStep, tagSpacing * 2.0);

        // The MRA tag always sits centred just above its own dimension line and is
        // never given a leader. Because (directionU, directionV) is normalized to
        // read left-to-right or bottom-to-top, this perpendicular is always the
        // drafting "above" side of the line:
        //   horizontal (1, 0)  -> (0, +1)      : directly above the line
        //   vertical   (0, 1)  -> (-1, 0)      : left of a bottom-to-top line
        //   sloped (cos, sin)  -> (-sin, cos)  : directly above the sloped line
        double aboveU = -directionV;
        double aboveV = directionU;

        double aboveOffset = projection.MmToModelFeet(Math.Max(0.0, options.MraTagOffsetMm));

        double midAlong = (minAlong + maxAlong) * 0.5;

        (double OriginU, double OriginV, double TagU, double TagV) AtTier(double tierOffset)
        {
            double lineOriginU = baseOriginU + (normalU * tierOffset);
            double lineOriginV = baseOriginV + (normalV * tierOffset);
            double lineMidU = lineOriginU + (directionU * midAlong);
            double lineMidV = lineOriginV + (directionV * midAlong);

            return (
                lineOriginU,
                lineOriginV,
                lineMidU + (aboveU * aboveOffset),
                lineMidV + (aboveV * aboveOffset));
        }

        // The tag never slides to an end of the line: when the centred tag plus
        // its dimension line collides with existing annotations, the whole line
        // (with its tag) steps outward instead.
        const int MaxTierAttempts = 6;
        double chosenTierOffset = tierStep * MaxTierAttempts;
        bool resolved = false;

        for (int pass = 0; pass < 2 && !resolved; pass++)
        {
            // The first pass also keeps the tag clear of the concrete host outline;
            // the second pass only needs annotation clearance so a host conflict can
            // never push the tag far away from its own line.
            bool respectHostZones = pass == 0 && options.AvoidConcreteHostInterior;

            for (int attempt = 0; attempt <= MaxTierAttempts; attempt++)
            {
                double candidateTierOffset = tierStep * attempt;
                (double candidateOriginU, double candidateOriginV, double candidateTagU, double candidateTagV) =
                    AtTier(candidateTierOffset);

                Rect2D probe = PlacementProbe(
                    candidateOriginU,
                    candidateOriginV,
                    candidateTagU,
                    candidateTagV,
                    directionU,
                    directionV,
                    minAlong,
                    maxAlong,
                    annotationBox,
                    tagSpacing * 0.5);

                bool annotationsClear = !occupiedMap.HasCollision(probe, tagSpacing, false);
                bool hostClear = !respectHostZones || !occupiedMap.HasCollision(probe, tagSpacing, true);

                if (annotationsClear && hostClear)
                {
                    chosenTierOffset = candidateTierOffset;
                    resolved = true;
                    break;
                }
            }
        }

        (double originU, double originV, double tagU, double tagV) = AtTier(chosenTierOffset);

        XYZ direction3D = projection.Right
            .Multiply(directionU)
            .Add(projection.Up.Multiply(directionV))
            .Normalize();

        XYZ normal3D = view.ViewDirection.Normalize();
        XYZ origin3D = projection.Unproject(originU, originV, depth);
        XYZ tagHead3D = projection.Unproject(tagU, tagV, depth);

        using var mraOptions = new MultiReferenceAnnotationOptions(mraType)
        {
            DimensionLineDirection = direction3D,
            DimensionLineOrigin = origin3D,
            TagHeadPosition = tagHead3D,
            DimensionPlaneNormal = normal3D
        };

        mraOptions.SetElementsToDimension(new List<ElementId> { candidate.ElementId });

        // MRA tags are always drawn without leaders so the text reads cleanly
        // above its own dimension line.
        try
        {
            mraOptions.TagHasLeader = false;
        }
        catch
        {
            // Some MRA/tag type combinations do not expose a leader switch.
        }

        MultiReferenceAnnotation? mra = MultiReferenceAnnotation.Create(doc, view.Id, mraOptions);
        if (mra is null)
        {
            return false;
        }

        doc.Regenerate();

        IndependentTag? mraTag = null;
        try
        {
            mraTag = doc.GetElement(mra.TagId) as IndependentTag;
        }
        catch
        {
            mraTag = null;
        }

        double angleRad = Math.Atan2(directionV, directionU);

        if (mraTag is not null)
        {
            try
            {
                mraTag.HasLeader = false;
            }
            catch
            {
                // Tag types that forbid leader changes keep Revit's default.
            }

            try
            {
                if (Math.Abs(directionV) < 0.01)
                {
                    mraTag.TagOrientation = TagOrientation.Horizontal;
                }
                else if (Math.Abs(directionU) < 0.01)
                {
                    mraTag.TagOrientation = TagOrientation.Vertical;
                }
                else
                {
                    mraTag.TagOrientation = TagOrientation.AnyModelDirection;
                    mraTag.RotationAngle = angleRad;
                }
            }
            catch
            {
                // Family-locked tags keep Revit's default orientation.
            }

            doc.Regenerate();

            EnsureTagAboveDimension(
                doc,
                view,
                projection,
                mraTag,
                originU,
                originV,
                directionU,
                directionV,
                aboveU,
                aboveV,
                minAlong,
                maxAlong,
                options.MraTagOffsetMm,
                depth);
        }

        RegisterElementBounds(mra, view, projection, occupiedMap, tagSpacing * 0.25);

        try
        {
            ElementId dimensionId = mra.DimensionId;
            if (dimensionId != ElementId.InvalidElementId)
            {
                RegisterElementBounds(
                    doc.GetElement(dimensionId),
                    view,
                    projection,
                    occupiedMap,
                    tagSpacing * 0.25);
            }
        }
        catch
        {
            // The MRA itself is registered; child bounds are optional.
        }

        try
        {
            ElementId tagId = mra.TagId;
            if (tagId != ElementId.InvalidElementId)
            {
                RegisterElementBounds(
                    doc.GetElement(tagId),
                    view,
                    projection,
                    occupiedMap,
                    tagSpacing * 0.25);
            }
        }
        catch
        {
            // The MRA itself is registered; child bounds are optional.
        }

        double reservationU = tagU;
        double reservationV = tagV;

        if (mraTag is not null)
        {
            try
            {
                (double headU, double headV, _) = projection.Project(mraTag.TagHeadPosition);
                if (double.IsFinite(headU) && double.IsFinite(headV))
                {
                    reservationU = headU;
                    reservationV = headV;
                }
            }
            catch
            {
                // Fall back to the planned tag head.
            }
        }

        // Reserve the planned tag-head box even when Revit reports no child bounds.
        Rect2D tagReservation = Rect2D
            .FromCenter(reservationU, reservationV, annotationBox, annotationBox)
            .Expand(tagSpacing * 0.25);
        occupiedMap.AddObstacle(tagReservation);

        return true;
    }

    /// <summary>
    /// Builds the area covered by a placed MRA: its dimension line plus the
    /// centred tag head box that sits above it.
    /// </summary>
    private static Rect2D PlacementProbe(
        double originU,
        double originV,
        double tagU,
        double tagV,
        double directionU,
        double directionV,
        double minAlong,
        double maxAlong,
        double annotationBox,
        double linePadding)
    {
        Rect2D lineBox = DimensionLineBox(
            originU,
            originV,
            directionU,
            directionV,
            minAlong,
            maxAlong,
            linePadding);

        Rect2D tagBox = Rect2D.FromCenter(tagU, tagV, annotationBox, annotationBox);

        return lineBox.Union(tagBox);
    }

    /// <summary>
    /// Returns the axis-aligned view-plane bounds of the dimension line segment
    /// running from <paramref name="minAlong"/> to <paramref name="maxAlong"/>.
    /// </summary>
    private static Rect2D DimensionLineBox(
        double originU,
        double originV,
        double directionU,
        double directionV,
        double minAlong,
        double maxAlong,
        double padding)
    {
        double startU = originU + (directionU * minAlong);
        double startV = originV + (directionV * minAlong);
        double endU = originU + (directionU * maxAlong);
        double endV = originV + (directionV * maxAlong);

        double pad = Math.Max(0.0, padding);

        return new Rect2D(
            Math.Min(startU, endU) - pad,
            Math.Min(startV, endV) - pad,
            Math.Max(startU, endU) + pad,
            Math.Max(startV, endV) + pad);
    }

    /// <summary>
    /// Verifies that the rotated tag really sits above its dimension line. When
    /// the measured tag bounds still touch the line the tag head is nudged along
    /// the "above" normal until the text is clear. The nudge is deliberately tiny so
    /// the tag stays close to the offset the user configured instead of jumping away
    /// from its dimension line.
    /// </summary>
    private static void EnsureTagAboveDimension(
        Document doc,
        View view,
        ViewPlaneProjection projection,
        IndependentTag tag,
        double originU,
        double originV,
        double directionU,
        double directionV,
        double aboveU,
        double aboveV,
        double minAlong,
        double maxAlong,
        double mraTagOffsetMm,
        double depth)
    {
        // A zero offset is a literal request: leave the tag exactly where Revit put it.
        if (mraTagOffsetMm <= 0.0)
        {
            return;
        }

        Rect2D lineBox = DimensionLineBox(
            originU,
            originV,
            directionU,
            directionV,
            minAlong,
            maxAlong,
            0.0);

        double nudge = projection.MmToModelFeet(0.5);

        for (int attempt = 0; attempt < 2; attempt++)
        {
            Rect2D tagBox;
            try
            {
                tagBox = projection.ProjectBoundingBox(tag.get_BoundingBox(view));
            }
            catch
            {
                return;
            }

            if (!tagBox.IsValid || !tagBox.Intersects(lineBox))
            {
                return;
            }

            try
            {
                (double headU, double headV, _) = projection.Project(tag.TagHeadPosition);
                tag.TagHeadPosition = projection.Unproject(
                    headU + (aboveU * nudge),
                    headV + (aboveV * nudge),
                    depth);
                doc.Regenerate();
            }
            catch
            {
                return;
            }
        }
    }

    /// <summary>
    /// Buckets a candidate by the dominant axis of its bar distribution (0 = along U,
    /// 1 = along V). Keeps MRA groups directionally consistent.
    /// </summary>
    private static int DirectionAxis(RebarCandidate candidate) =>
        Math.Abs(candidate.DistributionDirU) >= Math.Abs(candidate.DistributionDirV) ? 0 : 1;

    /// <summary>
    /// Uses the group's handle direction (the direction bars are distributed in)
    /// as the dimension line direction, then normalizes it so text always reads
    /// left-to-right or bottom-to-top. Falls back to the rail axis when Revit
    /// could not report a distribution path.
    /// </summary>
    private static (double U, double V) ResolveDirection(
        IReadOnlyList<RebarCandidate> group,
        RailSide side)
    {
        double sumU = 0.0;
        double sumV = 0.0;
        int contributors = 0;

        foreach (RebarCandidate candidate in group)
        {
            double length = Math.Sqrt(
                (candidate.DistributionDirU * candidate.DistributionDirU) +
                (candidate.DistributionDirV * candidate.DistributionDirV));

            if (length <= Epsilon)
            {
                continue;
            }

            sumU += candidate.DistributionDirU / length;
            sumV += candidate.DistributionDirV / length;
            contributors++;
        }

        double directionU;
        double directionV;

        double combinedLength = Math.Sqrt((sumU * sumU) + (sumV * sumV));

        if (contributors > 0 && combinedLength > 0.5)
        {
            directionU = sumU / combinedLength;
            directionV = sumV / combinedLength;
        }
        else
        {
            (directionU, directionV) = side is RailSide.Top or RailSide.Bottom
                ? (1.0, 0.0)
                : (0.0, 1.0);
        }

        // Snap near-axis directions so LinearFixed MRA types and text
        // orientation stay crisp.
        if (Math.Abs(directionU) >= 0.995)
        {
            directionU = 1.0;
            directionV = 0.0;
        }
        else if (Math.Abs(directionV) >= 0.995)
        {
            directionU = 0.0;
            directionV = 1.0;
        }
        else if (Math.Abs(directionU) >= Math.Abs(directionV))
        {
            if (directionU < 0.0)
            {
                directionU = -directionU;
                directionV = -directionV;
            }
        }
        else if (directionV < 0.0)
        {
            directionU = -directionU;
            directionV = -directionV;
        }

        return (directionU, directionV);
    }

    /// <summary>
    /// Picks the normal that pushes the dimension line toward the requested rail
    /// side. When the dimension line is parallel to that side, the line is
    /// stacked above (horizontal) or to the right (vertical) instead.
    /// </summary>
    private static (double U, double V) ResolveOutwardNormal(
        RailSide side,
        double directionU,
        double directionV)
    {
        double normalU = -directionV;
        double normalV = directionU;

        (double outwardU, double outwardV) = side switch
        {
            RailSide.Top => (0.0, 1.0),
            RailSide.Bottom => (0.0, -1.0),
            RailSide.Left => (-1.0, 0.0),
            RailSide.Right => (1.0, 0.0),
            _ => (0.0, 1.0)
        };

        double alignment = (normalU * outwardU) + (normalV * outwardV);

        if (alignment < -Epsilon)
        {
            normalU = -normalU;
            normalV = -normalV;
        }
        else if (Math.Abs(alignment) <= Epsilon)
        {
            // The rail side runs parallel to the dimension line. Prefer stacking
            // upward for horizontal dimensions and rightward for vertical ones.
            if (Math.Abs(directionV) <= Math.Abs(directionU))
            {
                if (normalV < 0.0)
                {
                    normalU = -normalU;
                    normalV = -normalV;
                }
            }
            else if (normalU < 0.0)
            {
                normalU = -normalU;
                normalV = -normalV;
            }
        }

        return (normalU, normalV);
    }

    private static List<RebarCandidate> SortGroup(List<RebarCandidate> group, RailSide side)
    {
        if (side is RailSide.Left or RailSide.Right)
        {
            group.Sort((left, right) =>
            {
                int comparison = right.BarBox2D.CenterV.CompareTo(left.BarBox2D.CenterV);
                if (comparison != 0)
                {
                    return comparison;
                }

                comparison = left.BarBox2D.CenterU.CompareTo(right.BarBox2D.CenterU);
                return comparison != 0
                    ? comparison
                    : left.ElementId.Value.CompareTo(right.ElementId.Value);
            });
        }
        else
        {
            group.Sort((left, right) =>
            {
                int comparison = left.BarBox2D.CenterU.CompareTo(right.BarBox2D.CenterU);
                if (comparison != 0)
                {
                    return comparison;
                }

                comparison = right.BarBox2D.CenterV.CompareTo(left.BarBox2D.CenterV);
                return comparison != 0
                    ? comparison
                    : left.ElementId.Value.CompareTo(right.ElementId.Value);
            });
        }

        return group;
    }

    private static IEnumerable<(double U, double V)> Corners(Rect2D rect)
    {
        if (!rect.IsValid)
        {
            yield break;
        }

        yield return (rect.MinU, rect.MinV);
        yield return (rect.MinU, rect.MaxV);
        yield return (rect.MaxU, rect.MinV);
        yield return (rect.MaxU, rect.MaxV);
    }

    private static double AverageAnchorDepth(IReadOnlyList<RebarCandidate> candidates)
    {
        if (candidates.Count == 0)
        {
            return 0.0;
        }

        double sum = 0.0;
        foreach (RebarCandidate candidate in candidates)
        {
            sum += candidate.AnchorDepth;
        }

        double average = sum / candidates.Count;
        return double.IsFinite(average) ? average : 0.0;
    }

    private static void RegisterElementBounds(
        Element? element,
        View view,
        ViewPlaneProjection projection,
        OccupiedMap2D occupiedMap,
        double padding)
    {
        if (element is null)
        {
            return;
        }

        try
        {
            BoundingBoxXYZ? bounds = element.get_BoundingBox(view);
            Rect2D rect = projection.ProjectBoundingBox(bounds);
            if (rect.IsValid && rect.Width > Epsilon && rect.Height > Epsilon)
            {
                occupiedMap.AddObstacle(rect.Expand(Math.Max(0.0, padding)));
            }
        }
        catch
        {
            // Bounds are a spacing aid; never fail placement because of them.
        }
    }

    private static void AddWarning(TaggingResult result, string message)
    {
        if (result.Warnings.Count < MaxAnnotationWarnings)
        {
            result.Warnings.Add(message);
        }
    }

    private static string CompactMessage(Exception exception)
    {
        string message = exception.Message.ReplaceLineEndings(" ").Trim();
        return message.Length <= 240 ? message : message[..240];
    }
}
