namespace BoredpileRebarBuilder.BridgeTools.Geometry;

/// <summary>
/// One annotatable rebar set as seen by <see cref="RebarTypeDeduplicator"/>. All values are
/// plain numbers and booleans so this helper stays free of any Revit API dependency.
/// </summary>
/// <param name="ElementId">Element id of the rebar set.</param>
/// <param name="RebarTypeId">Rebar Type (RebarBarType) element id; <c>0</c> or less means unknown.</param>
/// <param name="CanUseMra">True when a Multi-Rebar Annotation can be created for this set.</param>
/// <param name="BarCount">Number of bar positions in the set.</param>
/// <param name="Area2D">Projected view-plane area of the bar set bounds (square feet).</param>
public readonly record struct RebarTypeEntry(
    long ElementId,
    long RebarTypeId,
    bool CanUseMra,
    int BarCount,
    double Area2D);

/// <summary>
/// Pure helper that keeps at most one rebar set per Rebar Type so duplicate notation
/// of identical bar marks does not clutter the view.
/// </summary>
public static class RebarTypeDeduplicator
{
    /// <summary>
    /// Selects the representative element of each Rebar Type group.
    /// </summary>
    /// <param name="entries">Candidate entries to deduplicate.</param>
    /// <param name="alreadyTaggedTypeIds">
    /// Rebar Type ids already annotated in the view; matching entries are skipped entirely.
    /// Pass <c>null</c> to ignore the already-tagged set.
    /// </param>
    /// <param name="preferMra">True when MRA-capable entries should win their group.</param>
    /// <returns>The element ids to keep plus the number of dropped entries.</returns>
    public static (HashSet<long> KeepElementIds, int SkippedCount) SelectRepresentatives(
        IReadOnlyList<RebarTypeEntry> entries,
        IReadOnlySet<long>? alreadyTaggedTypeIds,
        bool preferMra)
    {
        var keep = new HashSet<long>();
        int skipped = 0;

        if (entries is null || entries.Count == 0)
        {
            return (keep, skipped);
        }

        var groups = new Dictionary<long, List<RebarTypeEntry>>();

        foreach (RebarTypeEntry entry in entries)
        {
            // An unknown Rebar Type cannot be compared with anything else.
            if (entry.RebarTypeId <= 0)
            {
                keep.Add(entry.ElementId);
                continue;
            }

            if (alreadyTaggedTypeIds is not null && alreadyTaggedTypeIds.Contains(entry.RebarTypeId))
            {
                skipped++;
                continue;
            }

            if (!groups.TryGetValue(entry.RebarTypeId, out List<RebarTypeEntry>? group))
            {
                group = new List<RebarTypeEntry>();
                groups.Add(entry.RebarTypeId, group);
            }

            group.Add(entry);
        }

        foreach (List<RebarTypeEntry> group in groups.Values)
        {
            RebarTypeEntry winner = group[0];

            for (int index = 1; index < group.Count; index++)
            {
                if (IsBetter(group[index], winner, preferMra))
                {
                    winner = group[index];
                }
            }

            keep.Add(winner.ElementId);
            skipped += group.Count - 1;
        }

        return (keep, skipped);
    }

    private static bool IsBetter(RebarTypeEntry candidate, RebarTypeEntry current, bool preferMra)
    {
        if (preferMra)
        {
            bool candidateMra = candidate.CanUseMra;
            bool currentMra = current.CanUseMra;

            if (candidateMra != currentMra)
            {
                return candidateMra;
            }
        }

        if (candidate.BarCount != current.BarCount)
        {
            return candidate.BarCount > current.BarCount;
        }

        if (Math.Abs(candidate.Area2D - current.Area2D) > 1e-9)
        {
            return candidate.Area2D > current.Area2D;
        }

        return candidate.ElementId < current.ElementId;
    }
}
