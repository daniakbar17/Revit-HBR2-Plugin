using BoredpileRebarBuilder.BridgeTools.Geometry;
using ViewportSize = BoredpileRebarBuilder.BridgeTools.Geometry.SheetLayoutPlanner.ViewportSize;
using SheetArea = BoredpileRebarBuilder.BridgeTools.Geometry.SheetLayoutPlanner.SheetArea;
using ViewportPlacement = BoredpileRebarBuilder.BridgeTools.Geometry.SheetLayoutPlanner.ViewportPlacement;
using BarZSpan = BoredpileRebarBuilder.BridgeTools.Geometry.SpliceElevationClustering.BarZSpan;

namespace BoredpileRebarBuilder.Tests;

/// <summary>
/// Extends the coverage of the newer structure presets (Pedestal LRB, Pierhead and
/// Kolom with many splice sections) on top of <see cref="SheetLayoutPlanner"/>, and adds
/// Kolom-specific edge cases for <see cref="SpliceElevationClustering"/>: butt / coupler
/// joints (zero lap), single-segment columns and columns whose bar count changes per cage.
/// </summary>
internal static class StructureViewLayoutAndSpliceTests
{
    private const double Tolerance = 1e-9;

    // Typical values used by the production caller.
    private const double MergeToleranceFeet = 0.98;   // 0.30 m
    private const double MaxLapLengthFeet = 9.84252;  // 3.00 m

    public static void RunAll(Action<string, Action> runTest)
    {
        runTest("79. SheetLayoutPlanner fits four compact Pedestal LRB views in one row",
            StructureViewLayout_PedestalLrbFourCompactViews_AllFitWithoutOverlap);
        runTest("80. SheetLayoutPlanner wraps five Pierhead views into neat aligned rows",
            StructureViewLayout_PierheadFiveViews_FitAndWrapIntoRows);
        runTest("81. SheetLayoutPlanner places seven Kolom viewports (tall elevation + 5 splices + 3D)",
            StructureViewLayout_KolomWithFiveSpliceSections_PlacesAllSeven);
        runTest("82. SheetLayoutPlanner flags overflowing viewports on an undersized sheet",
            StructureViewLayout_KolomWithFiveSpliceSections_OnSmallSheet_FlagsOverflow);
        runTest("83. SpliceElevationClustering reports a butt/coupler joint as one zone",
            StructureViewSplice_ButtCouplerJointInColumn_ReportsSingleZone);
        runTest("84. SpliceElevationClustering keeps butt joints when lap allowance is disabled",
            StructureViewSplice_CouplerColumnWithLapAllowanceDisabled_StillReportsButtJoint);
        runTest("85. SpliceElevationClustering returns ascending zones for couplers on every segment",
            StructureViewSplice_CouplerJointsOnEverySegment_ReturnsAscendingZones);
        runTest("86. SpliceElevationClustering returns no zones for a single full-height column",
            StructureViewSplice_SingleSegmentFullHeightColumn_ReturnsNoZones);
        runTest("87. SpliceElevationClustering ignores bar ends inside the end margins",
            StructureViewSplice_SingleSegmentColumnWithBarsInsideEndMargins_ReturnsNoZones);
        runTest("88. SpliceElevationClustering reports each uneven-cage transition as a splice zone",
            StructureViewSplice_ColumnWithUnevenBarsPerSegment_ReportsSpliceAtEachTransition);
        runTest("89. SpliceElevationClustering uneven-cage result is order independent",
            StructureViewSplice_ColumnWithUnevenBarsPerSegment_IsOrderIndependent);
    }

    // ---------------------------------------------------------------- Pedestal LRB

    private static List<ViewportSize> PedestalLrbViewports() =>
    [
        new(0.90, 0.90), // Tampak Atas
        new(0.80, 0.70), // Pot. Memanjang
        new(0.80, 0.70), // Pot. Melintang
        new(1.00, 0.90), // 3D Isometrik
    ];

    private static void StructureViewLayout_PedestalLrbFourCompactViews_AllFitWithoutOverlap()
    {
        var area = new SheetArea(0.0, 0.0, 6.0, 4.0);
        const double gap = 0.25;
        List<ViewportSize> items = PedestalLrbViewports();

        var placements = SheetLayoutPlanner.PlanShelfLayout(items, area, gap);

        AssertEqual(items.Count, placements.Count, "Placement count");
        AssertAllPlacementsFit(placements, "Pedestal LRB");
        AssertPlacementOrderIsPreserved(placements);
        AssertInsideUsableArea(placements, items, area);
        AssertNoOverlaps(placements, items, gap);

        // Four compact views are small enough to share the first row.
        foreach (ViewportPlacement placement in placements)
        {
            AssertClose(
                area.MaxY,
                placement.CenterY + (items[placement.Index].Height * 0.5),
                Tolerance,
                $"Pedestal LRB viewport {placement.Index} first-row alignment");
        }
    }

    // ---------------------------------------------------------------- Pierhead

    private static List<ViewportSize> PierheadViewports() =>
    [
        new(2.40, 1.20), // Tampak Atas
        new(2.40, 1.00), // Tampak Depan
        new(2.40, 1.00), // Pot. Memanjang
        new(1.40, 1.20), // Pot. Melintang
        new(2.00, 1.40), // 3D Isometrik
    ];

    private static void StructureViewLayout_PierheadFiveViews_FitAndWrapIntoRows()
    {
        var area = new SheetArea(0.0, 0.0, 6.0, 5.0);
        const double gap = 0.3;
        List<ViewportSize> items = PierheadViewports();

        var placements = SheetLayoutPlanner.PlanShelfLayout(items, area, gap);

        AssertEqual(items.Count, placements.Count, "Placement count");
        AssertAllPlacementsFit(placements, "Pierhead");
        AssertPlacementOrderIsPreserved(placements);
        AssertInsideUsableArea(placements, items, area);
        AssertNoOverlaps(placements, items, gap);

        // 2.4 + 0.3 + 2.4 = 5.1 ft on the first row, so the third view starts a new row
        // flush with the left margin; the 3D isometric wraps again onto a third row.
        AssertRowStartsAtLeftEdge(placements[0], items, area);
        AssertRowStartsAtLeftEdge(placements[2], items, area);
        AssertRowStartsAtLeftEdge(placements[4], items, area);

        AssertClose(area.MaxY, placements[0].CenterY + (items[0].Height * 0.5), Tolerance,
            "First row viewport 0 alignment");
        AssertClose(area.MaxY, placements[1].CenterY + (items[1].Height * 0.5), Tolerance,
            "First row viewport 1 alignment");
        AssertClose(
            placements[2].CenterY + (items[2].Height * 0.5),
            placements[3].CenterY + (items[3].Height * 0.5),
            Tolerance,
            "Second row top alignment");
        AssertTrue(
            placements[2].CenterY < placements[0].CenterY,
            "The second row must sit below the first row.");
    }

    // ---------------------------------------------------------------- Kolom, many splices

    private static List<ViewportSize> KolomWithFiveSpliceSectionsViewports() =>
    [
        new(1.00, 4.50), // Tampak Depan (tall column elevation)
        new(1.00, 0.80), // Pot. Sambungan 1
        new(1.00, 0.80), // Pot. Sambungan 2
        new(1.00, 0.80), // Pot. Sambungan 3
        new(1.00, 0.80), // Pot. Sambungan 4
        new(1.00, 0.80), // Pot. Sambungan 5
        new(1.40, 1.40), // 3D Isometrik
    ];

    private static void StructureViewLayout_KolomWithFiveSpliceSections_PlacesAllSeven()
    {
        var area = new SheetArea(0.0, 0.0, 8.0, 6.5);
        const double gap = 0.3;
        List<ViewportSize> items = KolomWithFiveSpliceSectionsViewports();

        var placements = SheetLayoutPlanner.PlanShelfLayout(items, area, gap);

        AssertEqual(7, placements.Count, "Placement count");
        AssertAllPlacementsFit(placements, "Kolom");
        AssertPlacementOrderIsPreserved(placements);
        AssertInsideUsableArea(placements, items, area);
        AssertNoOverlaps(placements, items, gap);

        // The five splice sections ride next to the tall elevation view on the first row.
        for (int i = 1; i <= 5; i++)
        {
            AssertClose(
                area.MaxY - (items[i].Height * 0.5),
                placements[i].CenterY,
                Tolerance,
                $"Kolom splice section {i} first-row alignment");
        }

        // The 3D isometric wraps below the tall elevation, back at the left margin.
        AssertRowStartsAtLeftEdge(placements[6], items, area);
        AssertTrue(
            placements[6].CenterY < placements[0].CenterY,
            "The 3D isometric must be placed below the first shelf row.");
    }

    private static void StructureViewLayout_KolomWithFiveSpliceSections_OnSmallSheet_FlagsOverflow()
    {
        // Deliberately undersized sheet: the tall elevation view is taller than the
        // usable height, so everything after the first row overflows as well.
        var area = new SheetArea(0.0, 0.0, 5.0, 3.0);
        const double gap = 0.3;
        List<ViewportSize> items = KolomWithFiveSpliceSectionsViewports();

        var placements = SheetLayoutPlanner.PlanShelfLayout(items, area, gap);

        // Every requested viewport still receives a placement so the caller can report
        // the overflow per view (SheetPlacementService counts !FitsInsideArea).
        AssertEqual(items.Count, placements.Count, "Placement count");
        AssertPlacementOrderIsPreserved(placements);

        AssertTrue(!placements[0].FitsInsideArea, "Tall elevation must overflow the 3.0 ft sheet");
        AssertTrue(placements[1].FitsInsideArea, "Splice section 1 must fit next to the elevation");
        AssertTrue(placements[2].FitsInsideArea, "Splice section 2 must fit next to the elevation");
        AssertTrue(placements[3].FitsInsideArea, "Splice section 3 must fit next to the elevation");
        AssertTrue(!placements[4].FitsInsideArea, "First item of the overflowing second row must not fit");
        AssertTrue(!placements[5].FitsInsideArea, "Splice section 5 must not fit");
        AssertTrue(!placements[6].FitsInsideArea, "3D isometric must not fit");

        AssertEqual(4, placements.Count(p => !p.FitsInsideArea), "Overflowing viewport count");
        AssertEqual(3, placements.Count(p => p.FitsInsideArea), "Fitting viewport count");
    }

    // ---------------------------------------------------------------- Splice: butt / coupler

    private static void StructureViewSplice_ButtCouplerJointInColumn_ReportsSingleZone()
    {
        // 12 lower bars and 12 upper bars butt exactly at 0.5 ft: lap length is zero,
        // so only the coincident end clustering can pair them.
        var bars = new List<BarZSpan>();
        AddBars(bars, -12.0, 0.5, count: 12);
        AddBars(bars, 0.5, 12.0, count: 12);

        var zones = SpliceElevationClustering.DetectSpliceZones(
            bars,
            hostMinZ: -12.0,
            hostMaxZ: 12.0,
            endMarginFeet: 0.5,
            mergeToleranceFeet: MergeToleranceFeet,
            maxLapLengthFeet: MaxLapLengthFeet);

        AssertEqual(1, zones.Count, "Zone count");
        AssertClose(0.5, zones[0].ElevationFeet, Tolerance, "Zone elevation");
        AssertEqual(24, zones[0].BarEndCount, "Zone bar end count");
    }

    private static void StructureViewSplice_CouplerColumnWithLapAllowanceDisabled_StillReportsButtJoint()
    {
        // A pure coupler design passes maxLapLengthFeet = 0; the butt-joint fallback must
        // still detect the joint instead of silently dropping every splice zone.
        var bars = new List<BarZSpan>();
        AddBars(bars, 0.0, 5.0, count: 8);
        AddBars(bars, 5.0, 10.0, count: 8);

        var zones = SpliceElevationClustering.DetectSpliceZones(
            bars,
            hostMinZ: 0.0,
            hostMaxZ: 10.0,
            endMarginFeet: 0.5,
            mergeToleranceFeet: 0.05,
            maxLapLengthFeet: 0.0);

        AssertEqual(1, zones.Count, "Zone count");
        AssertClose(5.0, zones[0].ElevationFeet, Tolerance, "Zone elevation");
        AssertEqual(16, zones[0].BarEndCount, "Zone bar end count");
    }

    private static void StructureViewSplice_CouplerJointsOnEverySegment_ReturnsAscendingZones()
    {
        // Three stacked cages butted together at 4.0 ft and 8.0 ft (no lap at all).
        var bars = new List<BarZSpan>();
        AddBars(bars, 0.0, 4.0, count: 8);
        AddBars(bars, 4.0, 8.0, count: 8);
        AddBars(bars, 8.0, 12.0, count: 8);

        var zones = SpliceElevationClustering.DetectSpliceZones(
            bars,
            hostMinZ: 0.0,
            hostMaxZ: 12.0,
            endMarginFeet: 0.5,
            mergeToleranceFeet: MergeToleranceFeet,
            maxLapLengthFeet: 0.0);

        AssertEqual(2, zones.Count, "Zone count");
        AssertClose(4.0, zones[0].ElevationFeet, Tolerance, "First zone elevation");
        AssertClose(8.0, zones[1].ElevationFeet, Tolerance, "Second zone elevation");
        foreach (var zone in zones)
        {
            AssertEqual(16, zone.BarEndCount, "Coupler zone bar end count");
        }

        AssertTrue(
            zones[1].ElevationFeet > zones[0].ElevationFeet,
            "Coupler zones must be ordered bottom to top.");
    }

    // ---------------------------------------------------------------- Splice: single segment

    private static void StructureViewSplice_SingleSegmentFullHeightColumn_ReturnsNoZones()
    {
        // All 16 bars run unbroken from base to top. With no internal bar ends the
        // generator falls back to a single mid-height "Pot. Tipikal" section.
        var bars = new List<BarZSpan>();
        AddBars(bars, 0.0, 12.0, count: 16);

        var zones = SpliceElevationClustering.DetectSpliceZones(
            bars,
            hostMinZ: 0.0,
            hostMaxZ: 12.0,
            endMarginFeet: 0.5,
            mergeToleranceFeet: MergeToleranceFeet,
            maxLapLengthFeet: MaxLapLengthFeet);

        AssertEqual(0, zones.Count, "Zone count");
    }

    private static void StructureViewSplice_SingleSegmentColumnWithBarsInsideEndMargins_ReturnsNoZones()
    {
        // Real modelled bars rarely reach the exact host extents; a small embedment at
        // both ends must still count as a normal termination, not as a splice.
        var bars = new List<BarZSpan>();
        AddBars(bars, 0.15, 11.85, count: 12);
        AddBars(bars, 0.0, 12.0, count: 4);

        var zones = SpliceElevationClustering.DetectSpliceZones(
            bars,
            hostMinZ: 0.0,
            hostMaxZ: 12.0,
            endMarginFeet: 0.5,
            mergeToleranceFeet: MergeToleranceFeet,
            maxLapLengthFeet: MaxLapLengthFeet);

        AssertEqual(0, zones.Count, "Zone count");
    }

    // ---------------------------------------------------------------- Splice: uneven bar counts

    private static void StructureViewSplice_ColumnWithUnevenBarsPerSegment_ReportsSpliceAtEachTransition()
    {
        // 16 bars at the bottom, 12 in the middle cage and 8 at the top. The 4 bars
        // dropped between the bottom and middle cage are curtailed as the upper cage
        // starts, which still has to be reported as a splice zone.
        //   cage 1 [ 0.0, 4.0] count 16
        //   cage 2 [ 3.6, 8.0] count 12 -> transition zone at (3.6 + 4.0) / 2 = 3.8
        //   cage 3 [ 7.6, 12.0] count 8 -> transition zone at (7.6 + 8.0) / 2 = 7.8
        var bars = new List<BarZSpan>();
        AddBars(bars, 0.0, 4.0, count: 16);
        AddBars(bars, 3.6, 8.0, count: 12);
        AddBars(bars, 7.6, 12.0, count: 8);

        var zones = SpliceElevationClustering.DetectSpliceZones(
            bars,
            hostMinZ: 0.0,
            hostMaxZ: 12.0,
            endMarginFeet: 0.5,
            mergeToleranceFeet: MergeToleranceFeet,
            maxLapLengthFeet: MaxLapLengthFeet);

        AssertEqual(2, zones.Count, "Zone count");

        AssertClose(3.8, zones[0].ElevationFeet, Tolerance, "First zone elevation");
        AssertEqual(28, zones[0].BarEndCount, "First zone bar end count (16 ends below + 12 starts above)");

        AssertClose(7.8, zones[1].ElevationFeet, Tolerance, "Second zone elevation");
        AssertEqual(20, zones[1].BarEndCount, "Second zone bar end count (12 ends below + 8 starts above)");

        AssertTrue(
            zones[1].ElevationFeet > zones[0].ElevationFeet,
            "Splice zones must be ordered bottom to top.");
    }

    private static void StructureViewSplice_ColumnWithUnevenBarsPerSegment_IsOrderIndependent()
    {
        // Same geometry as above but the cages are fed upper-first: the result must be
        // identical because clustering is order independent.
        var ascending = new List<BarZSpan>();
        AddBars(ascending, 0.0, 4.0, count: 16);
        AddBars(ascending, 3.6, 8.0, count: 12);
        AddBars(ascending, 7.6, 12.0, count: 8);

        var shuffled = new List<BarZSpan>();
        AddBars(shuffled, 7.6, 12.0, count: 8);
        AddBars(shuffled, 0.0, 4.0, count: 16);
        AddBars(shuffled, 3.6, 8.0, count: 12);

        var expected = SpliceElevationClustering.DetectSpliceZones(
            ascending, 0.0, 12.0, 0.5, MergeToleranceFeet, MaxLapLengthFeet);
        var actual = SpliceElevationClustering.DetectSpliceZones(
            shuffled, 0.0, 12.0, 0.5, MergeToleranceFeet, MaxLapLengthFeet);

        AssertEqual(expected.Count, actual.Count, "Zone count");
        for (int i = 0; i < expected.Count; i++)
        {
            AssertClose(expected[i].ElevationFeet, actual[i].ElevationFeet, Tolerance, $"Zone {i} elevation");
            AssertEqual(expected[i].BarEndCount, actual[i].BarEndCount, $"Zone {i} bar end count");
        }
    }

    // ---------------------------------------------------------------- helpers

    private static void AddBars(List<BarZSpan> bars, double minZ, double maxZ, int count)
    {
        for (int i = 0; i < count; i++)
        {
            bars.Add(new BarZSpan(minZ, maxZ));
        }
    }

    private static void AssertAllPlacementsFit(IReadOnlyList<ViewportPlacement> placements, string label)
    {
        foreach (ViewportPlacement placement in placements)
        {
            AssertTrue(
                placement.FitsInsideArea,
                $"{label} viewport {placement.Index} must fit inside the usable sheet area.");
        }
    }

    private static void AssertPlacementOrderIsPreserved(IReadOnlyList<ViewportPlacement> placements)
    {
        for (int i = 0; i < placements.Count; i++)
        {
            AssertEqual(i, placements[i].Index, "Placement order");
        }
    }

    private static void AssertRowStartsAtLeftEdge(
        ViewportPlacement placement,
        IReadOnlyList<ViewportSize> items,
        SheetArea area)
    {
        double leftEdge = placement.CenterX - (items[placement.Index].Width * 0.5);
        AssertClose(
            area.MinX,
            leftEdge,
            Tolerance,
            $"Viewport {placement.Index} left edge");
    }

    private static void AssertInsideUsableArea(
        IReadOnlyList<ViewportPlacement> placements,
        IReadOnlyList<ViewportSize> items,
        SheetArea area)
    {
        foreach (ViewportPlacement placement in placements)
        {
            if (!placement.FitsInsideArea)
            {
                continue;
            }

            double halfWidth = items[placement.Index].Width * 0.5;
            double halfHeight = items[placement.Index].Height * 0.5;

            AssertTrue(
                placement.CenterX - halfWidth >= area.MinX - Tolerance &&
                placement.CenterX + halfWidth <= area.MaxX + Tolerance &&
                placement.CenterY - halfHeight >= area.MinY - Tolerance &&
                placement.CenterY + halfHeight <= area.MaxY + Tolerance,
                $"Viewport {placement.Index} is not fully inside the usable sheet area.");
        }
    }

    private static void AssertNoOverlaps(
        IReadOnlyList<ViewportPlacement> placements,
        IReadOnlyList<ViewportSize> items,
        double gapFeet)
    {
        for (int a = 0; a < placements.Count; a++)
        {
            for (int b = a + 1; b < placements.Count; b++)
            {
                ViewportPlacement pa = placements[a];
                ViewportPlacement pb = placements[b];

                double aw = Math.Max(0.01, items[pa.Index].Width);
                double ah = Math.Max(0.01, items[pa.Index].Height);
                double bw = Math.Max(0.01, items[pb.Index].Width);
                double bh = Math.Max(0.01, items[pb.Index].Height);

                double horizontalSeparation =
                    Math.Abs(pa.CenterX - pb.CenterX) - ((aw + bw) * 0.5);
                double verticalSeparation =
                    Math.Abs(pa.CenterY - pb.CenterY) - ((ah + bh) * 0.5);

                AssertTrue(
                    horizontalSeparation >= gapFeet - Tolerance || verticalSeparation >= gapFeet - Tolerance,
                    $"Viewports {pa.Index} and {pb.Index} overlap or are closer than the required gap.");
            }
        }
    }

    private static void AssertEqual<T>(T expected, T actual, string label)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new Exception($"{label}: expected '{expected}', got '{actual}'.");
        }
    }

    private static void AssertClose(double expected, double actual, double tolerance, string label)
    {
        if (Math.Abs(expected - actual) > tolerance)
        {
            throw new Exception($"{label}: expected {expected:F4} ± {tolerance:F4}, got {actual:F4}.");
        }
    }

    private static void AssertTrue(bool condition, string message)
    {
        if (!condition)
        {
            throw new Exception(message);
        }
    }
}
