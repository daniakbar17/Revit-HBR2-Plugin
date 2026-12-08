using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using BoredpileRebarBuilder.BridgeTools.Geometry;

namespace BoredpileRebarBuilder.BridgeTools.Services;

/// <summary>
/// Inspects longitudinal rebars inside a vertical concrete host (e.g., Bored Pile or Kolom)
/// to detect internal bar splice / lap / cutoff elevations.
/// </summary>
public static class RebarSpliceDetectorService
{
    private const double FeetPerMm = 1.0 / 304.8;

    /// <summary>
    /// Backward-compatible wrapper for the original Bored Pile entry point.
    /// </summary>
    public static List<SpliceElevationClustering.SpliceZone> DetectBoredPileSplices(
        Document doc,
        Element hostElement,
        double hostMinZ,
        double hostMaxZ,
        double mergeToleranceMm)
    {
        return DetectVerticalHostSplices(doc, hostElement, hostMinZ, hostMaxZ, mergeToleranceMm);
    }

    /// <summary>
    /// Detects internal splice zones in feet along the global Z axis for any vertical host
    /// (Bored Pile, Kolom, pedestal, ...) whose main bars run predominantly vertical.
    /// </summary>
    public static List<SpliceElevationClustering.SpliceZone> DetectVerticalHostSplices(
        Document doc,
        Element hostElement,
        double hostMinZ,
        double hostMaxZ,
        double mergeToleranceMm)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(hostElement);

        List<Rebar> rebars = CollectHostRebars(doc, hostElement);
        if (rebars.Count == 0)
        {
            return [];
        }

        List<SpliceElevationClustering.BarZSpan> longitudinalSpans = [];

        foreach (Rebar rebar in rebars)
        {
            BoundingBoxXYZ? bb = rebar.get_BoundingBox(null);
            if (bb is null)
            {
                continue;
            }

            double dx = Math.Abs(bb.Max.X - bb.Min.X);
            double dy = Math.Abs(bb.Max.Y - bb.Min.Y);
            double dz = Math.Abs(bb.Max.Z - bb.Min.Z);

            // Filter out horizontal stirrups / spirals: longitudinal host bars are predominantly vertical.
            double horizontalSpan = Math.Max(dx, dy);
            if (dz < 150.0 * FeetPerMm)
            {
                continue;
            }

            // A rebar set arranged in a circle has horizontalSpan ~ pile diameter, while each individual bar is vertical.
            // Check individual centerline curves when available to distinguish vertical main bars from spiral/ties.
            if (TryExtractVerticalBarSpans(rebar, out List<SpliceElevationClustering.BarZSpan> curveSpans))
            {
                longitudinalSpans.AddRange(curveSpans);
            }
            else if (dz > horizontalSpan * 1.15)
            {
                longitudinalSpans.Add(new SpliceElevationClustering.BarZSpan(bb.Min.Z, bb.Max.Z));
            }
        }

        // Ignore bar terminations within 200 mm of pile top/bottom (normal cover/anchorage ends).
        double endMarginFeet = 200.0 * FeetPerMm;
        double mergeToleranceFeet = Math.Max(50.0, mergeToleranceMm) * FeetPerMm;

        return SpliceElevationClustering.DetectSpliceZones(
            longitudinalSpans,
            hostMinZ,
            hostMaxZ,
            endMarginFeet,
            mergeToleranceFeet,
            maxLapLengthFeet: 3000.0 * FeetPerMm);
    }

    /// <summary>
    /// Collects the host element id plus the ids of every reinforcement element hosted by it
    /// (Rebar, RebarInSystem, AreaReinforcement, PathReinforcement). Used to isolate
    /// a single structural element (and its rebar) inside generated views.
    /// </summary>
    public static HashSet<long> CollectHostAndRebarIds(Document doc, Element hostElement)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(hostElement);

        HashSet<long> ids = [hostElement.Id.Value];

        RebarHostData? hostData = RebarHostData.GetRebarHostData(hostElement);
        if (hostData is not null && hostData.IsValidHost())
        {
            AddElementIds(ids, hostData.GetRebarsInHost());
            AddElementIds(ids, hostData.GetAreaReinforcementsInHost());
            AddElementIds(ids, hostData.GetPathReinforcementsInHost());
        }

        // Fallback / supplement: rebars drawn inside the host bounding box without explicit host binding.
        BoundingBoxXYZ? hostBb = hostElement.get_BoundingBox(null);
        if (hostBb is null)
        {
            return ids;
        }

        const double padding = 0.1;
        Outline outline = new(
            new XYZ(hostBb.Min.X - padding, hostBb.Min.Y - padding, hostBb.Min.Z - padding),
            new XYZ(hostBb.Max.X + padding, hostBb.Max.Y + padding, hostBb.Max.Z + padding));

        BoundingBoxIntersectsFilter filter = new(outline);

        AddElementIds(ids, new FilteredElementCollector(doc).OfClass(typeof(Rebar)).WherePasses(filter));
        AddElementIds(ids, new FilteredElementCollector(doc).OfClass(typeof(RebarInSystem)).WherePasses(filter));
        AddElementIds(ids, new FilteredElementCollector(doc).OfClass(typeof(AreaReinforcement)).WherePasses(filter));
        AddElementIds(ids, new FilteredElementCollector(doc).OfClass(typeof(PathReinforcement)).WherePasses(filter));

        return ids;
    }

    private static void AddElementIds<TElement>(HashSet<long> ids, IEnumerable<TElement> elements)
        where TElement : Element
    {
        foreach (TElement element in elements)
        {
            ids.Add(element.Id.Value);
        }
    }

    private static List<Rebar> CollectHostRebars(Document doc, Element hostElement)
    {
        Dictionary<long, Rebar> unique = [];

        RebarHostData? hostData = RebarHostData.GetRebarHostData(hostElement);
        if (hostData is not null && hostData.IsValidHost())
        {
            foreach (Rebar bar in hostData.GetRebarsInHost())
            {
                unique[bar.Id.Value] = bar;
            }
        }

        // Fallback: if rebars were placed inside the pile's bounding box without explicit host binding.
        if (unique.Count == 0)
        {
            BoundingBoxXYZ? hostBb = hostElement.get_BoundingBox(null);
            if (hostBb is not null)
            {
                Outline outline = new(
                    new XYZ(hostBb.Min.X - 0.1, hostBb.Min.Y - 0.1, hostBb.Min.Z - 0.1),
                    new XYZ(hostBb.Max.X + 0.1, hostBb.Max.Y + 0.1, hostBb.Max.Z + 0.1));

                BoundingBoxIntersectsFilter filter = new(outline);
                foreach (Rebar bar in new FilteredElementCollector(doc)
                             .OfClass(typeof(Rebar))
                             .WherePasses(filter)
                             .Cast<Rebar>())
                {
                    unique[bar.Id.Value] = bar;
                }
            }
        }

        return unique.Values.ToList();
    }

    private static bool TryExtractVerticalBarSpans(
        Rebar rebar,
        out List<SpliceElevationClustering.BarZSpan> spans)
    {
        spans = [];
        try
        {
            IList<Curve> curves = rebar.GetCenterlineCurves(
                false,
                true,
                true,
                MultiplanarOption.IncludeOnlyPlanarCurves,
                0);

            if (curves is null || curves.Count == 0)
            {
                return false;
            }

            double minZ = double.MaxValue;
            double maxZ = double.MinValue;
            double minX = double.MaxValue;
            double maxX = double.MinValue;
            double minY = double.MaxValue;
            double maxY = double.MinValue;

            foreach (Curve curve in curves)
            {
                XYZ p0 = curve.GetEndPoint(0);
                XYZ p1 = curve.GetEndPoint(1);

                minX = Math.Min(minX, Math.Min(p0.X, p1.X));
                maxX = Math.Max(maxX, Math.Max(p0.X, p1.X));
                minY = Math.Min(minY, Math.Min(p0.Y, p1.Y));
                maxY = Math.Max(maxY, Math.Max(p0.Y, p1.Y));
                minZ = Math.Min(minZ, Math.Min(p0.Z, p1.Z));
                maxZ = Math.Max(maxZ, Math.Max(p0.Z, p1.Z));
            }

            double dz = maxZ - minZ;
            double dHoriz = Math.Max(maxX - minX, maxY - minY);

            // A single longitudinal bar is much taller vertically than its horizontal extent
            // (even with slight crank/jog at a lap splice).
            if (dz >= 150.0 * FeetPerMm && dz > dHoriz * 1.5)
            {
                spans.Add(new SpliceElevationClustering.BarZSpan(minZ, maxZ));
                return true;
            }

            return true; // Curves inspected; it's a stirrup/spiral/horizontal bar, so skip it.
        }
        catch
        {
            return false;
        }
    }
}
