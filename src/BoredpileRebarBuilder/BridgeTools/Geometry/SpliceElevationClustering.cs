namespace BoredpileRebarBuilder.BridgeTools.Geometry;

/// <summary>
/// Pure geometry helper that identifies internal longitudinal rebar splice / bar-cutoff
/// elevations inside a vertical structural element (such as a Bored Pile).
/// </summary>
public static class SpliceElevationClustering
{
    public readonly record struct BarZSpan(double MinZ, double MaxZ);

    public readonly record struct SpliceZone(double ElevationFeet, int BarEndCount);

    /// <summary>
    /// Finds distinct internal splice / bar-end zones along Z (in feet).
    /// Bar ends within <paramref name="endMarginFeet"/> of <paramref name="hostMinZ"/> or
    /// <paramref name="hostMaxZ"/> are treated as normal top/bottom bar terminations and ignored.
    /// Internal bar starts and bar ends within <paramref name="mergeToleranceFeet"/> are clustered
    /// together. Matching lower-start / upper-end clusters that form a lap splice (or a butt/coupler
    /// joint) are reported at the <b>midpoint of the lap splice</b>, so sections cut through the
    /// middle of the lap. Any remaining unmatched clusters (plain bar curtailment) are reported at
    /// their own elevation. Finally, zones within <paramref name="mergeToleranceFeet"/> are merged
    /// (weighted by bar-end count) and returned ordered from bottom to top.
    /// </summary>
    public static List<SpliceZone> DetectSpliceZones(
        IReadOnlyList<BarZSpan> barSpans,
        double hostMinZ,
        double hostMaxZ,
        double endMarginFeet,
        double mergeToleranceFeet,
        double maxLapLengthFeet = 9.84252) // ~3000 mm default max lap length
    {
        if (barSpans is null || barSpans.Count == 0)
        {
            return [];
        }

        double hostHeight = hostMaxZ - hostMinZ;
        if (hostHeight <= 1e-6)
        {
            return [];
        }

        double margin = Math.Max(0.0, Math.Min(endMarginFeet, hostHeight * 0.25));
        double tolerance = Math.Max(1e-4, mergeToleranceFeet);
        double maxLap = Math.Max(tolerance, maxLapLengthFeet);
        double lowerLimit = hostMinZ + margin;
        double upperLimit = hostMaxZ - margin;

        List<double> internalLowers = [];
        List<double> internalUppers = [];
        foreach (BarZSpan span in barSpans)
        {
            double lo = Math.Min(span.MinZ, span.MaxZ);
            double hi = Math.Max(span.MinZ, span.MaxZ);

            if (lo > lowerLimit && lo < upperLimit)
            {
                internalLowers.Add(lo);
            }

            if (hi > lowerLimit && hi < upperLimit)
            {
                internalUppers.Add(hi);
            }
        }

        if (internalLowers.Count == 0 && internalUppers.Count == 0)
        {
            return [];
        }

        List<ElevationCluster> lowerClusters = Cluster(internalLowers, tolerance);
        List<ElevationCluster> upperClusters = Cluster(internalUppers, tolerance);

        List<SpliceZone> zones = [];
        bool[] upperMatched = new bool[upperClusters.Count];

        foreach (ElevationCluster lower in lowerClusters)
        {
            int matchIndex = -1;
            double bestDistance = double.MaxValue;

            // 1) Prefer a true lap overlap: lower start at or below the upper end,
            //    separated by no more than the maximum lap length.
            for (int i = 0; i < upperClusters.Count; i++)
            {
                if (upperMatched[i])
                {
                    continue;
                }

                ElevationCluster upper = upperClusters[i];
                double delta = upper.CenterZ - lower.CenterZ;
                if (lower.CenterZ <= upper.CenterZ && delta <= maxLap)
                {
                    if (delta < bestDistance)
                    {
                        bestDistance = delta;
                        matchIndex = i;
                    }
                }
            }

            // 2) Otherwise accept a butt / coupler joint: nearly coincident ends.
            if (matchIndex < 0)
            {
                for (int i = 0; i < upperClusters.Count; i++)
                {
                    if (upperMatched[i])
                    {
                        continue;
                    }

                    double distance = Math.Abs(upperClusters[i].CenterZ - lower.CenterZ);
                    if (distance <= tolerance && distance < bestDistance)
                    {
                        bestDistance = distance;
                        matchIndex = i;
                    }
                }
            }

            if (matchIndex >= 0)
            {
                upperMatched[matchIndex] = true;
                ElevationCluster upper = upperClusters[matchIndex];
                double midpoint = (lower.CenterZ + upper.CenterZ) * 0.5;
                zones.Add(new SpliceZone(midpoint, lower.Count + upper.Count));
            }
            else
            {
                // Pure bar curtailment: no splicing partner, report the bar end itself.
                zones.Add(new SpliceZone(lower.CenterZ, lower.Count));
            }
        }

        for (int i = 0; i < upperClusters.Count; i++)
        {
            if (!upperMatched[i])
            {
                zones.Add(new SpliceZone(upperClusters[i].CenterZ, upperClusters[i].Count));
            }
        }

        if (zones.Count == 0)
        {
            return [];
        }

        return MergeZones(zones, tolerance);
    }

    private readonly record struct ElevationCluster(double CenterZ, int Count);

    /// <summary>
    /// Groups sorted elevations whose consecutive gap is within <paramref name="tolerance"/>,
    /// returning each group's average elevation and member count.
    /// </summary>
    private static List<ElevationCluster> Cluster(List<double> elevations, double tolerance)
    {
        List<ElevationCluster> clusters = [];
        if (elevations.Count == 0)
        {
            return clusters;
        }

        List<double> sorted = [.. elevations];
        sorted.Sort();

        double sum = sorted[0];
        double anchor = sorted[0];
        int count = 1;

        for (int i = 1; i < sorted.Count; i++)
        {
            double z = sorted[i];
            if (z - anchor <= tolerance)
            {
                sum += z;
                count++;
            }
            else
            {
                clusters.Add(new ElevationCluster(sum / count, count));
                sum = z;
                anchor = z;
                count = 1;
            }
        }

        clusters.Add(new ElevationCluster(sum / count, count));
        return clusters;
    }

    /// <summary>
    /// Merges zones whose elevations are within <paramref name="tolerance"/> of each other using a
    /// bar-end-count weighted average, then sorts the result bottom-to-top.
    /// </summary>
    private static List<SpliceZone> MergeZones(List<SpliceZone> zones, double tolerance)
    {
        List<SpliceZone> sorted = [.. zones];
        sorted.Sort((a, b) => a.ElevationFeet.CompareTo(b.ElevationFeet));

        List<SpliceZone> merged = [];
        double weightedSum = sorted[0].ElevationFeet * Math.Max(1, sorted[0].BarEndCount);
        double weight = Math.Max(1, sorted[0].BarEndCount);
        double anchor = sorted[0].ElevationFeet;

        for (int i = 1; i < sorted.Count; i++)
        {
            SpliceZone zone = sorted[i];
            double zoneWeight = Math.Max(1, zone.BarEndCount);

            if (zone.ElevationFeet - anchor <= tolerance)
            {
                weightedSum += zone.ElevationFeet * zoneWeight;
                weight += zoneWeight;
            }
            else
            {
                merged.Add(new SpliceZone(weightedSum / weight, (int)Math.Round(weight)));
                weightedSum = zone.ElevationFeet * zoneWeight;
                weight = zoneWeight;
                anchor = zone.ElevationFeet;
            }
        }

        merged.Add(new SpliceZone(weightedSum / weight, (int)Math.Round(weight)));
        return merged;
    }
}
