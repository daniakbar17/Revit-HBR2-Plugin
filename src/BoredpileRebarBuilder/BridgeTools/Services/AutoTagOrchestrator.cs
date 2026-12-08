using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BoredpileRebarBuilder.BridgeTools.Geometry;
using BoredpileRebarBuilder.BridgeTools.Models;

namespace BoredpileRebarBuilder.BridgeTools.Services;

/// <summary>
/// Top-level auto tagging pipeline: collect rebar, reserve existing annotations,
/// place MRA tags and fall back to plain category tags in a single transaction.
/// </summary>
public sealed class AutoTagOrchestrator
{
    public TaggingResult Execute(Document doc, UIDocument uiDoc, View view, TaggingOptions options)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(options);

        TaggingResult result = new();

        if (!ViewPlaneProjection.IsViewSupported(view))
        {
            result.Errors.Add(
                "The active view is not supported. Use a plan, engineering plan, section, elevation or detail view.");
            return result;
        }

        ViewPlaneProjection projection = new(view);
        OccupiedMap2D occupiedMap = new();

        RebarCollectorService collector = new();
        MraPlacementService mraService = new();
        CategoryTagPlacementService categoryService = new();

        (List<RebarCandidate> candidates, int skippedAlreadyTagged, int skippedUnsupported) =
            collector.Collect(doc, uiDoc, view, projection, options);

        result.TotalCandidates = candidates.Count;
        result.SkippedAlreadyTagged = skippedAlreadyTagged;
        result.SkippedUnsupported = skippedUnsupported;

        if (options.OneTagPerRebarType && candidates.Count > 0)
        {
            HashSet<long>? taggedTypeIds = options.SkipAlreadyTagged
                ? collector.CollectAlreadyTaggedRebarTypeIds(doc, view)
                : null;

            List<RebarTypeEntry> entries = new(candidates.Count);
            foreach (RebarCandidate candidate in candidates)
            {
                double area2D = candidate.BarBox2D.IsValid
                    ? candidate.BarBox2D.Width * candidate.BarBox2D.Height
                    : 0.0;

                entries.Add(new RebarTypeEntry(
                    candidate.ElementId.Value,
                    candidate.RebarTypeId.Value,
                    candidate.CanUseMra,
                    candidate.BarCount,
                    area2D));
            }

            bool preferMra =
                options.Strategy != HybridStrategy.CategoryTagOnly && options.MraTypeIdValue > 0;

            (HashSet<long> keepIds, int skippedDuplicate) =
                RebarTypeDeduplicator.SelectRepresentatives(entries, taggedTypeIds, preferMra);

            candidates = candidates
                .Where(candidate => keepIds.Contains(candidate.ElementId.Value))
                .ToList();

            result.SkippedDuplicateType = skippedDuplicate;
            result.TotalCandidates = candidates.Count;
        }

        if (candidates.Count > 0 &&
            options.Strategy != HybridStrategy.CategoryTagOnly &&
            options.MraTypeIdValue <= 0)
        {
            result.Warnings.Add(
                "No Multi-Rebar Annotation type is selected, so every candidate is tagged with a plain " +
                "category tag. Select an MRA type in the dialog to use Multi-Rebar Annotations.");
        }

        collector.SeedExistingAnnotations(doc, view, projection, occupiedMap);

        bool avoidHostInterior =
            options.AvoidConcreteHostInterior && options.PlacementMode == PlacementMode.OutsideHostRails;

        if (avoidHostInterior)
        {
            foreach (Rect2D hostBox in candidates
                         .Where(c => c.HostBox2D.IsValid)
                         .Select(c => c.HostBox2D)
                         .Distinct())
            {
                occupiedMap.AddHostZone(hostBox);
            }
        }

        // Route candidates to MRA placement or plain category tags.
        List<RebarCandidate> mraCandidates = [];
        List<RebarCandidate> categoryCandidates = [];

        foreach (RebarCandidate candidate in candidates)
        {
            bool canUseMra = candidate.CanUseMra && options.MraTypeIdValue > 0;

            switch (options.Strategy)
            {
                case HybridStrategy.MraOnly:
                    if (canUseMra)
                    {
                        mraCandidates.Add(candidate);
                    }
                    else
                    {
                        result.SkippedUnsupported++;
                    }
                    break;

                case HybridStrategy.CategoryTagOnly:
                    categoryCandidates.Add(candidate);
                    break;

                case HybridStrategy.AutoHybrid:
                default:
                    if (canUseMra)
                    {
                        mraCandidates.Add(candidate);
                    }
                    else
                    {
                        categoryCandidates.Add(candidate);
                    }
                    break;
            }
        }

        using Transaction tx = new(doc, "Bridge Auto Rebar Tag");
        try
        {
            tx.Start();

            // Pass 1: Multi-rebar annotations.
            List<RebarCandidate> fallbacks = [];
            if (mraCandidates.Count > 0)
            {
                fallbacks = mraService.PlaceMras(
                    doc, view, projection, occupiedMap, mraCandidates, options, result);
            }

            if (fallbacks.Count > 0)
            {
                if (options.Strategy == HybridStrategy.AutoHybrid)
                {
                    categoryCandidates.AddRange(fallbacks);
                    result.MraFallbackToCategory = fallbacks.Count;
                }
                else
                {
                    // MRA-only mode intentionally does not create category tags, but bars
                    // whose MRA failed must still be accounted for in the summary instead
                    // of silently disappearing.
                    result.SkippedUnsupported += fallbacks.Count;
                }
            }

            // Pass 2: Category tags (including MRA fallbacks).
            if (categoryCandidates.Count > 0)
            {
                categoryService.PlaceCategoryTags(
                    doc, view, projection, occupiedMap, categoryCandidates, options, result);
            }

            TransactionStatus status = tx.Commit();
            if (status != TransactionStatus.Committed)
            {
                result.Errors.Add($"Auto tagging transaction did not commit (status: {status}).");
            }
        }
        catch (Exception ex)
        {
            result.Errors.Add($"Auto tagging failed: {ex.Message}");
            result.FailedCount++;

            try
            {
                if (tx.GetStatus() == TransactionStatus.Started)
                {
                    tx.RollBack();
                }
            }
            catch
            {
                // Rolling back is best effort; the original error is already recorded.
            }
        }

        return result;
    }
}
