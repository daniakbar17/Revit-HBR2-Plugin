using System.IO;
using System.IO.Compression;
using BoredpileRebarBuilder.BridgeTools.Geometry;
using BoredpileRebarBuilder.BridgeTools.Models;
using BoredpileRebarBuilder.BridgeTools.Services;

namespace BoredpileRebarBuilder.Tests;

/// <summary>
/// Self-contained tests for the ported BridgeRebarAutoTag helpers
/// (<c>BoredpileRebarBuilder.BridgeTools.*</c>). Every test is pure (no Revit API),
/// so it runs inside the zero-NuGet console test runner.
/// </summary>
internal static class BridgeToolsTests
{
    public static void RunAll(Action<string, Action> runTest)
    {
        runTest("49. BridgeTools SpacingPreset values and detection",
            BridgeTools_SpacingPreset_GetAndDetect);
        runTest("50. BridgeTools SpliceElevationClustering finds lap-splice midpoint",
            BridgeTools_SpliceClustering_FindsLapMidpoint);
        runTest("51. BridgeTools SheetLayoutPlanner wraps viewports without overlap",
            BridgeTools_SheetLayoutPlanner_NonOverlappingWrap);
        runTest("52. BridgeTools OccupiedMap2D placement and collision avoidance",
            BridgeTools_OccupiedMap2D_AvoidsCollision);
        runTest("53. BridgeTools RebarSchedule 16 enabled default columns and hidden Partition",
            BridgeTools_RebarSchedule_DefaultColumnsAndHiddenPartition);
        runTest("54. BridgeTools RebarSchedule calculator unit weights and row grouping",
            BridgeTools_RebarSchedule_CalculatorWeightAndGrouping);
        runTest("55. BridgeTools RebarSchedule CSV / XLSX / HTML export",
            BridgeTools_RebarSchedule_ExportCsvXlsxHtml);
        runTest("56. BridgeTools RebarSchedule filtering by Partition and BarDiameter",
            BridgeTools_RebarSchedule_FilteringByPartitionAndDiameter);
        runTest("57. BridgeTools RebarSchedule multi-level sorting",
            BridgeTools_RebarSchedule_MultiLevelSorting);
        runTest("58. BridgeTools RebarSchedule formatting and filter/sort settings round-trip",
            BridgeTools_RebarSchedule_FormattingAndSettingsRoundTrip);
        runTest("59. BridgeTools MRA tag offset setting and one-tag-per-rebar-type deduplication",
            BridgeTools_AutoTag_MraOffsetAndTypeDeduplication);
    }

    // -----------------------------------------------------------------
    // 49. Spacing presets
    // -----------------------------------------------------------------

    private static void BridgeTools_SpacingPreset_GetAndDetect()
    {
        (double HostOffsetMm, double TagSpacingMm, double TierStepMm) compact =
            TaggingOptions.GetPresetValues(SpacingPreset.Compact);
        AssertClose(5.0, compact.HostOffsetMm, 1e-9, "Compact HostOffsetMm");
        AssertClose(1.5, compact.TagSpacingMm, 1e-9, "Compact TagSpacingMm");
        AssertClose(5.0, compact.TierStepMm, 1e-9, "Compact TierStepMm");

        (double HostOffsetMm, double TagSpacingMm, double TierStepMm) standard =
            TaggingOptions.GetPresetValues(SpacingPreset.Standard);
        AssertClose(8.0, standard.HostOffsetMm, 1e-9, "Standard HostOffsetMm");
        AssertClose(2.5, standard.TagSpacingMm, 1e-9, "Standard TagSpacingMm");
        AssertClose(7.0, standard.TierStepMm, 1e-9, "Standard TierStepMm");

        (double HostOffsetMm, double TagSpacingMm, double TierStepMm) spacious =
            TaggingOptions.GetPresetValues(SpacingPreset.Spacious);
        AssertClose(12.0, spacious.HostOffsetMm, 1e-9, "Spacious HostOffsetMm");
        AssertClose(4.0, spacious.TagSpacingMm, 1e-9, "Spacious TagSpacingMm");
        AssertClose(10.0, spacious.TierStepMm, 1e-9, "Spacious TierStepMm");

        // Custom falls back to the Standard triple (it only means "not a named preset").
        (double HostOffsetMm, double TagSpacingMm, double TierStepMm) custom =
            TaggingOptions.GetPresetValues(SpacingPreset.Custom);
        AssertClose(8.0, custom.HostOffsetMm, 1e-9, "Custom fallback HostOffsetMm");
        AssertClose(2.5, custom.TagSpacingMm, 1e-9, "Custom fallback TagSpacingMm");
        AssertClose(7.0, custom.TierStepMm, 1e-9, "Custom fallback TierStepMm");

        // DetectPreset round-trips every named preset.
        AssertEqual(SpacingPreset.Compact,
            TaggingOptions.DetectPreset(5.0, 1.5, 5.0), "Detect Compact");
        AssertEqual(SpacingPreset.Standard,
            TaggingOptions.DetectPreset(8.0, 2.5, 7.0), "Detect Standard");
        AssertEqual(SpacingPreset.Spacious,
            TaggingOptions.DetectPreset(12.0, 4.0, 10.0), "Detect Spacious");

        // The 0.001 mm tolerance is honoured on both sides of the boundary.
        AssertEqual(SpacingPreset.Compact,
            TaggingOptions.DetectPreset(5.0005, 1.5, 5.0), "Detect inside tolerance");
        AssertEqual(SpacingPreset.Custom,
            TaggingOptions.DetectPreset(5.01, 1.5, 5.0), "Detect outside tolerance");

        // Mixed values that match no preset are Custom.
        AssertEqual(SpacingPreset.Custom,
            TaggingOptions.DetectPreset(9.0, 2.5, 7.0), "Detect mixed triple -> Custom");
        AssertEqual(SpacingPreset.Custom,
            TaggingOptions.DetectPreset(8.0, 2.5, 7.5), "Detect mixed tier step -> Custom");

        // Fresh options ship the Standard values.
        var options = new TaggingOptions();
        AssertEqual(SpacingPreset.Standard, options.SpacingPreset, "Default SpacingPreset");
        AssertEqual(SpacingPreset.Standard,
            TaggingOptions.DetectPreset(options.HostOffsetMm, options.TagSpacingMm, options.TierStepMm),
            "Fresh TaggingOptions matches Standard");
    }

    // -----------------------------------------------------------------
    // 50. Splice elevation clustering
    // -----------------------------------------------------------------

    private static void BridgeTools_SpliceClustering_FindsLapMidpoint()
    {
        // Lower bar -20 .. -8, upper bar -9.2 .. 0 (model feet).
        // Both outer terminations sit on the host ends and must be ignored,
        // leaving a single lap whose midpoint is (-9.2 + -8) / 2 = -8.6.
        var spans = new List<SpliceElevationClustering.BarZSpan>
        {
            new(-20.0, -8.0),
            new(-9.2, 0.0)
        };

        List<SpliceElevationClustering.SpliceZone> zones =
            SpliceElevationClustering.DetectSpliceZones(
                spans,
                hostMinZ: -20.0,
                hostMaxZ: 0.0,
                endMarginFeet: 1.0,
                mergeToleranceFeet: 0.1);

        AssertEqual(1, zones.Count, "Single lap zone");
        AssertClose(-8.6, zones[0].ElevationFeet, 1e-9, "Lap midpoint elevation");
        AssertEqual(2, zones[0].BarEndCount, "Lap zone bar-end count");

        // No spans -> no zones.
        AssertEqual(0,
            SpliceElevationClustering.DetectSpliceZones(
                Array.Empty<SpliceElevationClustering.BarZSpan>(), -20.0, 0.0, 1.0, 0.1).Count,
            "Empty bar span list yields no zones");

        // A third bar that stops short at -3 has no lower bar to splice into, so its
        // end surfaces as a plain bar-curtailment zone next to the lap.
        var withCurtailment = new List<SpliceElevationClustering.BarZSpan>
        {
            new(-20.0, -8.0),
            new(-9.2, 0.0),
            new(-20.0, -3.0) // runs bottom-to-top but ends below the host top -> curtailment at -3
        };

        List<SpliceElevationClustering.SpliceZone> multi =
            SpliceElevationClustering.DetectSpliceZones(
                withCurtailment,
                hostMinZ: -20.0,
                hostMaxZ: 0.0,
                endMarginFeet: 1.0,
                mergeToleranceFeet: 0.1);

        AssertEqual(2, multi.Count, "Lap + curtailment zone count");
        AssertTrue(multi[0].ElevationFeet < multi[1].ElevationFeet,
            "Splice zones sorted bottom-to-top");
        AssertClose(-8.6, multi[0].ElevationFeet, 1e-9, "Lower zone is the lap midpoint");
        AssertEqual(2, multi[0].BarEndCount, "Lap zone keeps both bar ends");
        AssertClose(-3.0, multi[1].ElevationFeet, 1e-9, "Upper zone is the bar curtailment");
        AssertEqual(1, multi[1].BarEndCount, "Curtailment zone has a single bar end");
    }

    // -----------------------------------------------------------------
    // 51. Sheet layout planner (shelf packing)
    // -----------------------------------------------------------------

    private static void BridgeTools_SheetLayoutPlanner_NonOverlappingWrap()
    {
        var area = new SheetLayoutPlanner.SheetArea(0.0, 0.0, 100.0, 60.0);
        const double gap = 2.0;
        const double itemWidth = 20.0;
        const double itemHeight = 15.0;

        var items = new List<SheetLayoutPlanner.ViewportSize>();
        for (int i = 0; i < 7; i++)
        {
            items.Add(new SheetLayoutPlanner.ViewportSize(itemWidth, itemHeight));
        }

        List<SheetLayoutPlanner.ViewportPlacement> placements =
            SheetLayoutPlanner.PlanShelfLayout(items, area, gap);

        AssertEqual(items.Count, placements.Count, "Every viewport is placed");
        for (int i = 0; i < placements.Count; i++)
        {
            AssertEqual(i, placements[i].Index, $"Placement[{i}].Index preserves order");
            AssertTrue(placements[i].FitsInsideArea, $"Viewport[{i}] fits inside the sheet area");
        }

        // Four 20 ft viewports + three 2 ft gaps = 86 ft fit on the first shelf.
        int rowSwitches = 0;
        for (int i = 1; i < placements.Count; i++)
        {
            if (Math.Abs(placements[i].CenterY - placements[i - 1].CenterY) > 1e-9)
            {
                rowSwitches++;
            }
        }

        AssertEqual(1, rowSwitches, "Seven viewports wrap onto exactly two shelves");
        AssertEqual(placements[0].CenterY, placements[3].CenterY, "First shelf holds four viewports");
        AssertClose(placements[0].CenterX, placements[4].CenterX, 1e-9,
            "Second shelf restarts from the left edge");

        // Exact shelf geometry: row 1 top = 60, row 2 top = 60 - 15 - 2 = 43.
        AssertClose(52.5, placements[0].CenterY, 1e-9, "Shelf 1 center Y");
        AssertClose(35.5, placements[4].CenterY, 1e-9, "Shelf 2 center Y");
        AssertClose(10.0, placements[0].CenterX, 1e-9, "Shelf 1 first center X");
        AssertClose(10.0, placements[4].CenterX, 1e-9, "Shelf 2 first center X");

        var rects = new List<Rect2D>(placements.Count);
        foreach (SheetLayoutPlanner.ViewportPlacement placement in placements)
        {
            Rect2D rect = Rect2D.FromCenter(
                placement.CenterX, placement.CenterY, itemWidth, itemHeight);

            AssertTrue(rect.MinU >= area.MinX - 1e-9 && rect.MaxU <= area.MaxX + 1e-9,
                $"Viewport {placement.Index} stays inside the sheet horizontally");
            AssertTrue(rect.MinV >= area.MinY - 1e-9 && rect.MaxV <= area.MaxY + 1e-9,
                $"Viewport {placement.Index} stays inside the sheet vertically");

            rects.Add(rect);
        }

        for (int i = 0; i < rects.Count; i++)
        {
            for (int j = i + 1; j < rects.Count; j++)
            {
                double overlapU = Math.Min(rects[i].MaxU, rects[j].MaxU)
                                  - Math.Max(rects[i].MinU, rects[j].MinU);
                double overlapV = Math.Min(rects[i].MaxV, rects[j].MaxV)
                                  - Math.Max(rects[i].MinV, rects[j].MinV);

                AssertTrue(overlapU <= 1e-9 || overlapV <= 1e-9,
                    $"Viewports {i} and {j} do not overlap ({overlapU:F3} x {overlapV:F3})");
            }
        }

        // A viewport wider than the usable area is flagged instead of silently cropped.
        var tooWide = new List<SheetLayoutPlanner.ViewportSize>
        {
            new(area.Width + 20.0, 10.0)
        };

        List<SheetLayoutPlanner.ViewportPlacement> oversized =
            SheetLayoutPlanner.PlanShelfLayout(tooWide, area, gap);
        AssertEqual(1, oversized.Count, "Oversized viewport still returns one placement");
        AssertTrue(!oversized[0].FitsInsideArea, "Oversized viewport is flagged as not fitting");

        AssertEqual(0, SheetLayoutPlanner.PlanShelfLayout(
            Array.Empty<SheetLayoutPlanner.ViewportSize>(), area, gap).Count,
            "Empty viewport list yields no placements");
    }

    // -----------------------------------------------------------------
    // 52. Occupied map 2D
    // -----------------------------------------------------------------

    private static void BridgeTools_OccupiedMap2D_AvoidsCollision()
    {
        var map = new OccupiedMap2D();

        // Obstacle: U -5..5, V -5..5.
        map.AddObstacle(Rect2D.FromCenter(0.0, 0.0, 10.0, 10.0));
        AssertEqual(1, map.Obstacles.Count, "One obstacle registered");

        AssertTrue(map.HasCollision(Rect2D.FromCenter(0.0, 0.0, 4.0, 4.0), 0.0),
            "Box inside the obstacle collides");
        AssertTrue(!map.HasCollision(Rect2D.FromCenter(30.0, 30.0, 4.0, 4.0), 0.0),
            "Distant box is free");

        // Candidate U 5.5..9.5 sits 0.5 ft to the right of the obstacle.
        Rect2D besideObstacle = Rect2D.FromCenter(7.5, 0.0, 4.0, 4.0);
        AssertTrue(!map.HasCollision(besideObstacle, 0.4), "0.4 ft gap is still clear");
        AssertTrue(map.HasCollision(besideObstacle, 1.0), "1.0 ft gap reports a collision");

        // Host zones are only honoured when explicitly requested.
        map.AddHostZone(Rect2D.FromCenter(0.0, 30.0, 10.0, 10.0));
        Rect2D insideHostZone = Rect2D.FromCenter(0.0, 30.0, 4.0, 4.0);
        AssertTrue(!map.HasCollision(insideHostZone, 0.0),
            "Host zone ignored by default (obstacles only)");
        AssertTrue(map.HasCollision(insideHostZone, 0.0, checkHostZones: true),
            "Host zone honoured when requested");

        // Rail search: an existing run of tags blocks the whole desired Top rail band,
        // so the planner must step outward to the next tier.
        map.AddObstacle(Rect2D.FromCenter(0.0, 8.0, 200.0, 3.0));

        (double U, double V) rail = map.FindRailPosition(
            desiredU: 0.0,
            desiredV: 8.0,
            width: 4.0,
            height: 2.0,
            side: RailSide.Top,
            gap: 0.5,
            tierStep: 3.0,
            avoidHostZones: false);

        Rect2D railProbe = Rect2D.FromCenter(rail.U, rail.V, 4.0, 2.0);
        AssertTrue(!map.HasCollision(railProbe, 0.5),
            "Rail placement is collision free with the requested gap");
        AssertTrue(rail.V >= 8.0 + 3.0 - 1e-9,
            $"Top rail steps outward to the next tier (V={rail.V:F2})");
        AssertClose(0.0, rail.U, 1e-9, "Rail stays centred on the desired U");

        // Local offset search: keep tags near their rebar but clear of obstacles.
        var localMap = new OccupiedMap2D();
        localMap.AddObstacle(Rect2D.FromCenter(0.0, 0.0, 6.0, 6.0));

        (double U, double V) local = localMap.FindLocalOffsetPosition(
            anchorU: 0.0,
            anchorV: 0.0,
            width: 3.0,
            height: 3.0,
            initialOffset: 5.0,
            gap: 0.5,
            tierStep: 2.0);

        AssertTrue(!localMap.HasCollision(Rect2D.FromCenter(local.U, local.V, 3.0, 3.0), 0.5),
            "Local offset placement is collision free");
        AssertTrue(Math.Sqrt((local.U * local.U) + (local.V * local.V)) >= 5.0 - 1e-9,
            "Local offset keeps at least the initial offset from the anchor");

        // Invalid rectangles are ignored instead of polluting the map.
        map.AddObstacle(Rect2D.Empty);
        AssertEqual(2, map.Obstacles.Count, "Invalid obstacle is ignored");
    }

    // -----------------------------------------------------------------
    // 53. Default schedule columns
    // -----------------------------------------------------------------

    private static void BridgeTools_RebarSchedule_DefaultColumnsAndHiddenPartition()
    {
        List<RebarScheduleColumnConfig> columns = RebarScheduleOptions.CreateDefaultColumns();

        AssertEqual(21, columns.Count, "CreateDefaultColumns count");
        for (int i = 0; i < columns.Count; i++)
        {
            AssertEqual(i, columns[i].Order, $"Column[{i}].Order");
            AssertTrue(columns[i].Header.Length > 0, $"Column[{i}] has a header");
            AssertTrue(columns[i].WidthMm > 0.0, $"Column[{i}] has a positive width");
        }

        List<RebarScheduleColumnConfig> enabled = columns.Where(c => c.Enabled).ToList();
        AssertEqual(16, enabled.Count, "Enabled default columns");

        RebarScheduleColumnKey[] expectedOrder =
        [
            RebarScheduleColumnKey.Partition,
            RebarScheduleColumnKey.BarType,
            RebarScheduleColumnKey.BendingDetailNative,
            RebarScheduleColumnKey.BarDiameter,
            RebarScheduleColumnKey.SpacingMm,
            RebarScheduleColumnKey.DimA,
            RebarScheduleColumnKey.DimB,
            RebarScheduleColumnKey.DimC,
            RebarScheduleColumnKey.DimD,
            RebarScheduleColumnKey.DimE,
            RebarScheduleColumnKey.DimF,
            RebarScheduleColumnKey.BarLengthMm,
            RebarScheduleColumnKey.Quantity,
            RebarScheduleColumnKey.TotalLengthM,
            RebarScheduleColumnKey.UnitWeightKgPerM,
            RebarScheduleColumnKey.TotalWeightKg
        ];

        AssertEqual(expectedOrder.Length, enabled.Count, "Enabled column order count");
        for (int i = 0; i < expectedOrder.Length; i++)
        {
            AssertEqual(expectedOrder[i], enabled[i].Key, $"Enabled column[{i}] key");
        }

        RebarScheduleColumnConfig partition =
            columns.Single(c => c.Key == RebarScheduleColumnKey.Partition);
        AssertTrue(partition.Enabled, "Partition stays enabled for filtering");
        AssertTrue(partition.IsHidden, "Partition IsHidden == true");
        AssertEqual("Partition", partition.Header, "Partition header");

        AssertTrue(columns.Where(c => c.Key != RebarScheduleColumnKey.Partition)
                .All(c => !c.IsHidden),
            "Partition is the only hidden column");

        RebarScheduleColumnKey[] disabled =
        [
            RebarScheduleColumnKey.RowNumber,
            RebarScheduleColumnKey.HostMark,
            RebarScheduleColumnKey.RebarNumber,
            RebarScheduleColumnKey.ShapeCode,
            RebarScheduleColumnKey.Comments
        ];

        foreach (RebarScheduleColumnKey key in disabled)
        {
            RebarScheduleColumnConfig column = columns.Single(c => c.Key == key);
            AssertTrue(!column.Enabled, $"{key} is disabled by default");
            AssertTrue(!column.IsHidden, $"{key} is not hidden, just disabled");
        }

        // Options snapshot mirrors the schema version and the default table layout.
        var options = new RebarScheduleOptions();
        AssertEqual(RebarScheduleOptions.CurrentColumnsSchemaVersion, options.ColumnsSchemaVersion,
            "ColumnsSchemaVersion");
        AssertEqual(16, options.Columns.Count(c => c.Enabled), "Options enabled column count");
        AssertTrue(options.Columns.Single(c => c.Key == RebarScheduleColumnKey.Partition).IsHidden,
            "Options Partition is hidden");
        AssertTrue(Math.Abs(options.SteelDensityKgPerM3 - 7850.0) < 1e-9,
            "Default steel density is 7850 kg/m3");
    }

    // -----------------------------------------------------------------
    // 54. Schedule calculator
    // -----------------------------------------------------------------

    private static void BridgeTools_RebarSchedule_CalculatorWeightAndGrouping()
    {
        // Nominal unit weights: pi * d^2 / 4 * 7850.
        AssertClose(1.5783, RebarScheduleCalculator.ComputeUnitWeightKgPerM(16.0), 0.0005,
            "D16 unit weight kg/m");
        AssertClose(2.9840, RebarScheduleCalculator.ComputeUnitWeightKgPerM(22.0), 0.0005,
            "D22 unit weight kg/m");
        AssertClose(6.3135, RebarScheduleCalculator.ComputeUnitWeightKgPerM(32.0), 0.0005,
            "D32 unit weight kg/m");
        AssertClose(0.0, RebarScheduleCalculator.ComputeUnitWeightKgPerM(0.0), 1e-12,
            "Zero diameter yields zero unit weight");
        AssertClose(0.0, RebarScheduleCalculator.ComputeUnitWeightKgPerM(-16.0), 1e-12,
            "Negative diameter yields zero unit weight");
        AssertClose(0.0, RebarScheduleCalculator.ComputeUnitWeightKgPerM(16.0, 0.0), 1e-12,
            "Zero density yields zero unit weight");

        AssertClose(18.9396, RebarScheduleCalculator.ComputeTotalWeightKg(16.0, 12.0), 0.001,
            "12 m of D16 weighs 18.94 kg");
        AssertClose(0.0, RebarScheduleCalculator.ComputeTotalWeightKg(16.0, 0.0), 1e-12,
            "Zero length yields zero weight");

        // Two B1 rows merge; B2 stays separate.
        var rawRows = new List<RebarScheduleRow>
        {
            new()
            {
                HostMark = "BP1",
                Partition = "Zona-A",
                RebarNumber = "B1",
                BarType = "Main",
                ShapeCode = "00",
                BarDiameterMm = 16.0,
                Quantity = 4,
                BarLengthMm = 12000.0
            },
            new()
            {
                HostMark = "BP1",
                Partition = "Zona-A",
                RebarNumber = "B1",
                BarType = "Main",
                ShapeCode = "00",
                BarDiameterMm = 16.0,
                Quantity = 6,
                BarLengthMm = 12000.0
            },
            new()
            {
                HostMark = "BP1",
                Partition = "Zona-A",
                RebarNumber = "B2",
                BarType = "Spiral",
                ShapeCode = "00",
                BarDiameterMm = 22.0,
                Quantity = 2,
                BarLengthMm = 6000.0
            }
        };

        List<RebarScheduleRow> grouped =
            RebarScheduleCalculator.BuildRows(rawRows, groupByHostAndBar: true);

        AssertEqual(2, grouped.Count, "Grouped row count");
        AssertEqual(1, grouped[0].RowNumber, "First grouped row number");
        AssertEqual(2, grouped[1].RowNumber, "Second grouped row number");
        AssertEqual("B1", grouped[0].RebarNumber, "Grouped rows sorted by rebar number (B1 first)");

        RebarScheduleRow b1 = grouped[0];
        AssertEqual(10, b1.Quantity, "Merged B1 quantity 4 + 6");
        AssertClose(120.0, b1.TotalLengthM, 1e-9, "Merged B1 total length 10 x 12 m");
        AssertClose(1.5783, b1.UnitWeightKgPerM, 0.0005, "Merged B1 unit weight");
        AssertClose(189.398, b1.TotalWeightKg, 0.01, "Merged B1 total weight");
        AssertClose(b1.Quantity * b1.BarLengthMm / 1000.0, b1.TotalLengthM, 1e-9,
            "Grouped total length equals quantity x bar length");

        RebarScheduleRow b2 = grouped[1];
        AssertEqual(2, b2.Quantity, "B2 quantity");
        AssertClose(12.0, b2.TotalLengthM, 1e-9, "B2 total length");
        AssertClose(2.9840, b2.UnitWeightKgPerM, 0.0005, "B2 unit weight");
        AssertClose(35.809, b2.TotalWeightKg, 0.01, "B2 total weight");

        // Without grouping each input row survives, renumbered 1..3.
        List<RebarScheduleRow> ungrouped =
            RebarScheduleCalculator.BuildRows(rawRows, groupByHostAndBar: false);

        AssertEqual(3, ungrouped.Count, "Ungrouped row count");
        for (int i = 0; i < ungrouped.Count; i++)
        {
            AssertEqual(i + 1, ungrouped[i].RowNumber, $"Ungrouped row[{i}] number");
        }

        AssertEqual(12, ungrouped.Sum(r => r.Quantity), "Ungrouped quantity total equals grouped quantity total");

        // Per-diameter summary.
        List<DiameterWeightSummary> summary =
            RebarScheduleCalculator.SummarizeByDiameter(grouped);

        AssertEqual(2, summary.Count, "Summary diameter bucket count");
        AssertEqual(16.0, summary[0].DiameterMm, "Summary first diameter ascending");
        AssertEqual(10, summary[0].TotalBars, "D16 summary bar count");
        AssertClose(120.0, summary[0].TotalLengthM, 1e-9, "D16 summary length");
        AssertClose(189.398, summary[0].TotalWeightKg, 0.01, "D16 summary weight");
        AssertEqual(22.0, summary[1].DiameterMm, "Summary second diameter ascending");
        AssertEqual(2, summary[1].TotalBars, "D22 summary bar count");
        AssertClose(35.809, summary[1].TotalWeightKg, 0.01, "D22 summary weight");

        AssertEqual(0, RebarScheduleCalculator.BuildRows(
            Array.Empty<RebarScheduleRow>(), groupByHostAndBar: true).Count,
            "Empty input yields no rows");
    }

    // -----------------------------------------------------------------
    // 55. Schedule export
    // -----------------------------------------------------------------

    private static void BridgeTools_RebarSchedule_ExportCsvXlsxHtml()
    {
        string tempDir = Path.Combine(
            Path.GetTempPath(), "BridgeToolsTests_" + Guid.NewGuid().ToString("N"));

        try
        {
            Directory.CreateDirectory(tempDir);

            var rawRows = new List<RebarScheduleRow>
            {
                new()
                {
                    HostMark = "BP1",
                    Partition = "Zona-A",
                    RebarNumber = "B1",
                    BarType = "Main",
                    ShapeCode = "21",
                    BarDiameterMm = 16.0,
                    Quantity = 4,
                    BarLengthMm = 12000.0,
                    DimAMm = 500.0,
                    Comments = "uji",
                    ShapePoints2D = new List<ShapePoint2D>
                    {
                        new(0.0, 0.0),
                        new(0.0, 500.0)
                    }
                },
                new()
                {
                    HostMark = "BP1",
                    Partition = "Zona-A",
                    RebarNumber = "B2",
                    BarType = "Spiral",
                    ShapeCode = "00",
                    BarDiameterMm = 22.0,
                    Quantity = 2,
                    BarLengthMm = 6000.0
                }
            };

            List<RebarScheduleRow> rows =
                RebarScheduleCalculator.BuildRows(rawRows, groupByHostAndBar: true);
            AssertEqual(2, rows.Count, "Export fixture row count");

            var options = new RebarScheduleOptions
            {
                ScheduleName = "Jadwal Uji",
                ExportFormat = ScheduleExportFormat.Csv
            };

            // ---------------- CSV ----------------
            string csvPath = Path.Combine(tempDir, "schedule.csv");
            options.ExportFilePath = csvPath;

            string? csvWritten = RebarScheduleExportService.Export(rows, options);
            AssertEqual(Path.GetFullPath(csvPath), csvWritten ?? string.Empty, "CSV export path");
            AssertTrue(File.Exists(csvPath), "CSV file exists");

            string csv = File.ReadAllText(csvPath);
            AssertTrue(!csv.Contains("Partition", StringComparison.Ordinal),
                "CSV omits the hidden Partition header");
            AssertTrue(!csv.Contains("Zona-A", StringComparison.Ordinal),
                "CSV omits hidden Partition values");
            AssertTrue(csv.Contains("Bending Detail", StringComparison.Ordinal),
                "CSV keeps visible columns");
            AssertTrue(csv.Contains("Bar Diameter", StringComparison.Ordinal),
                "CSV contains the bar diameter header");
            AssertTrue(csv.Contains("Main", StringComparison.Ordinal),
                "CSV contains the visible bar type");
            AssertTrue(csv.Contains("Grand Total", StringComparison.Ordinal),
                "CSV contains the weight grand total block");

            // ---------------- XLSX ----------------
            string xlsxPath = Path.Combine(tempDir, "schedule.xlsx");
            options.ExportFormat = ScheduleExportFormat.ExcelXlsx;
            options.ExportFilePath = xlsxPath;

            string? xlsxWritten = RebarScheduleExportService.Export(rows, options);
            AssertEqual(Path.GetFullPath(xlsxPath), xlsxWritten ?? string.Empty, "XLSX export path");
            AssertTrue(File.Exists(xlsxPath), "XLSX file exists");

            byte[] zipHeader = new byte[2];
            using (FileStream probe = File.OpenRead(xlsxPath))
            {
                AssertEqual(2, probe.Read(zipHeader, 0, 2), "XLSX header bytes read");
            }

            AssertEqual((byte)'P', zipHeader[0], "XLSX starts with ZIP magic 'P'");
            AssertEqual((byte)'K', zipHeader[1], "XLSX starts with ZIP magic 'K'");

            using (ZipArchive archive = ZipFile.OpenRead(xlsxPath))
            {
                List<ZipArchiveEntry> sheets = archive.Entries
                    .Where(e => e.FullName.StartsWith("xl/worksheets/sheet", StringComparison.Ordinal) &&
                                e.FullName.EndsWith(".xml", StringComparison.Ordinal))
                    .ToList();

                AssertEqual(2, sheets.Count, "XLSX contains exactly 2 worksheets");
                AssertTrue(archive.GetEntry("xl/workbook.xml") != null, "XLSX has workbook.xml");
                AssertTrue(archive.GetEntry("xl/styles.xml") != null, "XLSX has styles.xml");

                ZipArchiveEntry sheet1 = archive.GetEntry("xl/worksheets/sheet1.xml")!;
                using var reader = new StreamReader(sheet1.Open());
                string sheetXml = reader.ReadToEnd();

                AssertTrue(sheetXml.Contains("Bar Diameter", StringComparison.Ordinal),
                    "XLSX schedule sheet has the bar diameter header");
                AssertTrue(!sheetXml.Contains("Partition", StringComparison.Ordinal),
                    "XLSX schedule sheet omits the hidden Partition column");
            }

            // ---------------- HTML ----------------
            string htmlPath = Path.Combine(tempDir, "schedule.html");
            options.ExportFormat = ScheduleExportFormat.HtmlPrintable;
            options.ExportFilePath = htmlPath;

            string? htmlWritten = RebarScheduleExportService.Export(rows, options);
            AssertEqual(Path.GetFullPath(htmlPath), htmlWritten ?? string.Empty, "HTML export path");
            AssertTrue(File.Exists(htmlPath), "HTML file exists");

            string html = File.ReadAllText(htmlPath);
            AssertTrue(html.Contains("<svg", StringComparison.Ordinal),
                "HTML embeds the inline SVG bending detail");
            AssertTrue(html.Contains("</svg>", StringComparison.Ordinal), "HTML SVG is closed");
            AssertTrue(html.Contains("<table", StringComparison.Ordinal), "HTML contains the schedule table");
            AssertTrue(html.Contains("Jadwal Uji", StringComparison.Ordinal),
                "HTML uses the configured schedule name");
            AssertTrue(!html.Contains("Zona-A", StringComparison.Ordinal),
                "HTML omits hidden Partition values");

            // Exporting with ExportFormat.None is a no-op and must not write a file.
            options.ExportFormat = ScheduleExportFormat.None;
            options.ExportFilePath = Path.Combine(tempDir, "not-written.csv");
            AssertTrue(RebarScheduleExportService.Export(rows, options) == null,
                "ExportFormat.None returns null");
            AssertTrue(!File.Exists(options.ExportFilePath), "ExportFormat.None writes no file");
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    // -----------------------------------------------------------------
    // 56. Schedule filtering
    // -----------------------------------------------------------------

    private static void BridgeTools_RebarSchedule_FilteringByPartitionAndDiameter()
    {
        // Two P147S rows and two BP-zone rows; diameters straddle the 16 mm cut-off.
        var rows = new List<RebarScheduleRow>
        {
            new()
            {
                RowNumber = 1,
                HostMark = "BP1",
                Partition = "P147S",
                RebarNumber = "B1",
                BarType = "Main",
                BarDiameterMm = 16.0,
                Quantity = 4,
                BarLengthMm = 12000.0
            },
            new()
            {
                RowNumber = 2,
                HostMark = "BP1",
                Partition = "P147S",
                RebarNumber = "B2",
                BarType = "Main",
                BarDiameterMm = 22.0,
                Quantity = 2,
                BarLengthMm = 9000.0
            },
            new()
            {
                RowNumber = 3,
                HostMark = "BP2",
                Partition = "BP-Zone",
                RebarNumber = "B3",
                BarType = "Stirrup",
                BarDiameterMm = 16.0,
                Quantity = 8,
                BarLengthMm = 6000.0
            },
            new()
            {
                RowNumber = 4,
                HostMark = "BP2",
                Partition = "BP-Zone",
                RebarNumber = "B4",
                BarType = "Stirrup",
                BarDiameterMm = 12.0,
                Quantity = 10,
                BarLengthMm = 3000.0
            }
        };

        // String filter: Partition Equals "P147S" keeps exactly the two P147S rows.
        List<ScheduleFilterRule> partitionEquals =
        [
            new()
            {
                Column = RebarScheduleColumnKey.Partition,
                Operator = ScheduleFilterOperator.Equals,
                Value = "P147S"
            }
        ];

        List<RebarScheduleRow> p147s =
            RebarScheduleCalculator.ApplyFilters(rows, partitionEquals);
        AssertEqual(2, p147s.Count, "Partition Equals P147S row count");
        AssertEqual("B1", p147s[0].RebarNumber, "Partition Equals keeps B1 first");
        AssertEqual("B2", p147s[1].RebarNumber, "Partition Equals keeps B2 second");
        AssertTrue(p147s.All(r => r.Partition == "P147S"),
            "Partition Equals only keeps matching partitions");

        // String filter: Partition Contains "BP" keeps exactly the two BP-Zone rows.
        List<ScheduleFilterRule> partitionContains =
        [
            new()
            {
                Column = RebarScheduleColumnKey.Partition,
                Operator = ScheduleFilterOperator.Contains,
                Value = "BP"
            }
        ];

        List<RebarScheduleRow> bpZone =
            RebarScheduleCalculator.ApplyFilters(rows, partitionContains);
        AssertEqual(2, bpZone.Count, "Partition Contains BP row count");
        AssertTrue(bpZone.All(r => r.Partition.Contains("BP", StringComparison.Ordinal)),
            "Partition Contains only keeps matching partitions");

        // Numeric filter: BarDiameter GreaterOrEqual "16" keeps D16, D22 and D16.
        List<ScheduleFilterRule> diameterAtLeast16 =
        [
            new()
            {
                Column = RebarScheduleColumnKey.BarDiameter,
                Operator = ScheduleFilterOperator.GreaterOrEqual,
                Value = "16"
            }
        ];

        List<RebarScheduleRow> heavyBars =
            RebarScheduleCalculator.ApplyFilters(rows, diameterAtLeast16);
        AssertEqual(3, heavyBars.Count, "BarDiameter >= 16 row count");
        AssertTrue(heavyBars.All(r => r.BarDiameterMm >= 16.0),
            "BarDiameter >= 16 only keeps bars at or above the limit");

        // Multiple rules are combined with AND: P147S and D22 leaves one row.
        List<ScheduleFilterRule> combined = [.. partitionEquals, .. diameterAtLeast16];
        combined[1] = new ScheduleFilterRule
        {
            Column = RebarScheduleColumnKey.BarDiameter,
            Operator = ScheduleFilterOperator.GreaterOrEqual,
            Value = "22"
        };

        List<RebarScheduleRow> combinedRows =
            RebarScheduleCalculator.ApplyFilters(rows, combined);
        AssertEqual(1, combinedRows.Count, "Combined Partition + BarDiameter row count");
        AssertEqual("B2", combinedRows[0].RebarNumber, "Combined filters keep B2");

        // No filters is a no-op.
        AssertEqual(rows.Count,
            RebarScheduleCalculator.ApplyFilters(rows, []).Count,
            "Empty filter list keeps every row");
    }

    // -----------------------------------------------------------------
    // 57. Schedule multi-level sorting
    // -----------------------------------------------------------------

    private static void BridgeTools_RebarSchedule_MultiLevelSorting()
    {
        // Deliberately unsorted input: D16, D32 (long), D32 (short), D22.
        var rawRows = new List<RebarScheduleRow>
        {
            new()
            {
                HostMark = "BP2",
                Partition = "P147S",
                RebarNumber = "B10",
                BarType = "Main",
                BarDiameterMm = 16.0,
                Quantity = 2,
                BarLengthMm = 4000.0
            },
            new()
            {
                HostMark = "BP1",
                Partition = "P147S",
                RebarNumber = "B1",
                BarType = "Main",
                BarDiameterMm = 32.0,
                Quantity = 1,
                BarLengthMm = 12000.0
            },
            new()
            {
                HostMark = "BP1",
                Partition = "P147S",
                RebarNumber = "B2",
                BarType = "Main",
                BarDiameterMm = 32.0,
                Quantity = 3,
                BarLengthMm = 6000.0
            },
            new()
            {
                HostMark = "BP2",
                Partition = "P147S",
                RebarNumber = "B20",
                BarType = "Main",
                BarDiameterMm = 22.0,
                Quantity = 2,
                BarLengthMm = 9000.0
            }
        };

        var options = new RebarScheduleOptions
        {
            // Keep one row per input bar mark so the sort is the only reorder step.
            GroupByHostAndBar = false,
            SortRules =
            [
                new()
                {
                    Column = RebarScheduleColumnKey.BarDiameter,
                    Ascending = false
                },
                new()
                {
                    Column = RebarScheduleColumnKey.BarLengthMm,
                    Ascending = true
                }
            ]
        };

        List<RebarScheduleRow> sorted =
            RebarScheduleCalculator.BuildRows(rawRows, options);

        AssertEqual(4, sorted.Count, "Sorted row count");

        // D32 (6000 mm) -> D32 (12000 mm) -> D22 -> D16, renumbered 1..4.
        string[] expectedOrder = ["B2", "B1", "B20", "B10"];
        for (int i = 0; i < expectedOrder.Length; i++)
        {
            AssertEqual(expectedOrder[i], sorted[i].RebarNumber,
                $"Sorted row[{i}] bar mark");
            AssertEqual(i + 1, sorted[i].RowNumber, $"Sorted row[{i}] renumbered");
        }

        AssertEqual(32.0, sorted[0].BarDiameterMm, "Primary sort is diameter descending");
        AssertEqual(32.0, sorted[1].BarDiameterMm, "D32 ties keep descending diameter");
        AssertEqual(22.0, sorted[2].BarDiameterMm, "D22 follows the D32 rows");
        AssertEqual(16.0, sorted[3].BarDiameterMm, "D16 sorts last");
        AssertClose(6000.0, sorted[0].BarLengthMm, 1e-9,
            "Secondary sort puts the shorter D32 first");
        AssertClose(12000.0, sorted[1].BarLengthMm, 1e-9,
            "Secondary sort puts the longer D32 second");
    }

    // -----------------------------------------------------------------
    // 58. Schedule formatting / filter / sort settings round-trip
    // -----------------------------------------------------------------

    private static void BridgeTools_RebarSchedule_FormattingAndSettingsRoundTrip()
    {
        string tempDir = Path.Combine(
            Path.GetTempPath(), "BridgeToolsScheduleSettings_" + Guid.NewGuid().ToString("N"));

        try
        {
            Directory.CreateDirectory(tempDir);
            string settingsPath = Path.Combine(tempDir, "schedule_settings.json");

            var options = new RebarScheduleOptions
            {
                ScheduleName = "Jadwal Filter Uji",
                Filters =
                [
                    new()
                    {
                        Column = RebarScheduleColumnKey.Partition,
                        Operator = ScheduleFilterOperator.Equals,
                        Value = "P147S"
                    },
                    new()
                    {
                        Column = RebarScheduleColumnKey.BarDiameter,
                        Operator = ScheduleFilterOperator.GreaterOrEqual,
                        Value = "16"
                    }
                ],
                SortRules =
                [
                    new()
                    {
                        Column = RebarScheduleColumnKey.BarDiameter,
                        Ascending = false
                    },
                    new()
                    {
                        Column = RebarScheduleColumnKey.BarLengthMm,
                        Ascending = true
                    }
                ]
            };

            RebarScheduleColumnConfig partition =
                options.Columns.Single(c => c.Key == RebarScheduleColumnKey.Partition);
            partition.Alignment = ScheduleColumnAlignment.Center;
            partition.TotalMode = ScheduleTotalMode.Totals;
            partition.WidthMm = 33.5;

            RebarScheduleColumnConfig quantity =
                options.Columns.Single(c => c.Key == RebarScheduleColumnKey.Quantity);
            quantity.Alignment = ScheduleColumnAlignment.Right;
            quantity.TotalMode = ScheduleTotalMode.Totals;
            quantity.WidthMm = 19.0;

            RebarScheduleSettingsStore.SaveTo(settingsPath, options);
            AssertTrue(File.Exists(settingsPath), "Schedule settings file exists");

            RebarScheduleOptions loaded =
                RebarScheduleSettingsStore.LoadFrom(settingsPath);

            AssertEqual("Jadwal Filter Uji", loaded.ScheduleName, "Schedule name round-trip");

            // Filters survive the JSON round-trip unchanged.
            AssertEqual(2, loaded.Filters.Count, "Saved filter count");
            AssertEqual(RebarScheduleColumnKey.Partition, loaded.Filters[0].Column,
                "Filter[0] column");
            AssertEqual(ScheduleFilterOperator.Equals, loaded.Filters[0].Operator,
                "Filter[0] operator");
            AssertEqual("P147S", loaded.Filters[0].Value, "Filter[0] value");
            AssertEqual(RebarScheduleColumnKey.BarDiameter, loaded.Filters[1].Column,
                "Filter[1] column");
            AssertEqual(ScheduleFilterOperator.GreaterOrEqual, loaded.Filters[1].Operator,
                "Filter[1] operator");
            AssertEqual("16", loaded.Filters[1].Value, "Filter[1] value");

            // Sort rules keep their column and direction.
            AssertEqual(2, loaded.SortRules.Count, "Saved sort rule count");
            AssertEqual(RebarScheduleColumnKey.BarDiameter, loaded.SortRules[0].Column,
                "Sort[0] column");
            AssertTrue(!loaded.SortRules[0].Ascending, "Sort[0] descending");
            AssertEqual(RebarScheduleColumnKey.BarLengthMm, loaded.SortRules[1].Column,
                "Sort[1] column");
            AssertTrue(loaded.SortRules[1].Ascending, "Sort[1] ascending");

            // Column formatting survives the JSON round-trip unchanged.
            RebarScheduleColumnConfig loadedPartition =
                loaded.Columns.Single(c => c.Key == RebarScheduleColumnKey.Partition);
            AssertEqual(ScheduleColumnAlignment.Center, loadedPartition.Alignment,
                "Partition alignment");
            AssertEqual(ScheduleTotalMode.Totals, loadedPartition.TotalMode,
                "Partition total mode");
            AssertClose(33.5, loadedPartition.WidthMm, 1e-9, "Partition width");
            AssertTrue(loadedPartition.IsHidden, "Partition stays hidden after load");

            RebarScheduleColumnConfig loadedQuantity =
                loaded.Columns.Single(c => c.Key == RebarScheduleColumnKey.Quantity);
            AssertEqual(ScheduleColumnAlignment.Right, loadedQuantity.Alignment,
                "Quantity alignment");
            AssertEqual(ScheduleTotalMode.Totals, loadedQuantity.TotalMode,
                "Quantity total mode");
            AssertClose(19.0, loadedQuantity.WidthMm, 1e-9, "Quantity width");

            // Columns the user did not touch still carry the default formatting.
            RebarScheduleColumnConfig loadedComments =
                loaded.Columns.Single(c => c.Key == RebarScheduleColumnKey.Comments);
            AssertEqual(ScheduleColumnAlignment.Left, loadedComments.Alignment,
                "Untouched column keeps the default alignment");
            AssertEqual(ScheduleTotalMode.None, loadedComments.TotalMode,
                "Untouched column keeps no total");
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    // -----------------------------------------------------------------
    // 59. MRA tag offset + one-tag-per-rebar-type deduplication
    // -----------------------------------------------------------------

    private static void BridgeTools_AutoTag_MraOffsetAndTypeDeduplication()
    {
        // Fresh options ship the 2 mm MRA tag offset and type dedup enabled.
        var defaults = new TaggingOptions();
        AssertClose(2.0, defaults.MraTagOffsetMm, 1e-9, "Default MraTagOffsetMm");
        AssertTrue(defaults.OneTagPerRebarType, "Default OneTagPerRebarType is true");

        // The two new settings survive a settings.json round-trip.
        string tempDir = Path.Combine(
            Path.GetTempPath(), "BridgeToolsTaggingSettings_" + Guid.NewGuid().ToString("N"));

        try
        {
            Directory.CreateDirectory(tempDir);
            string settingsPath = Path.Combine(tempDir, "tagging_settings.json");

            var saved = new TaggingOptions
            {
                MraTagOffsetMm = 1.5,
                OneTagPerRebarType = false
            };

            SettingsStore.SaveTo(settingsPath, saved);
            AssertTrue(File.Exists(settingsPath), "Tagging settings file exists");

            TaggingOptions loaded = SettingsStore.LoadFrom(settingsPath);
            AssertClose(1.5, loaded.MraTagOffsetMm, 1e-9, "Loaded MraTagOffsetMm");
            AssertTrue(!loaded.OneTagPerRebarType, "Loaded OneTagPerRebarType is false");
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }

        // Type 100: a multi-bar MRA entry with the highest bar count wins.
        // Type 200: no MRA anywhere, so the largest Area2D wins.
        // Type 300: already tagged, so every entry is skipped.
        List<RebarTypeEntry> entries =
        [
            new(1, 100, false, 1, 10.0),
            new(2, 100, true, 8, 5.0),
            new(3, 100, true, 4, 20.0),
            new(4, 200, false, 1, 2.0),
            new(5, 200, false, 1, 9.0),
            new(6, 300, true, 6, 30.0)
        ];

        HashSet<long> alreadyTaggedTypeIds = [300];

        (HashSet<long> keep, int skipped) =
            RebarTypeDeduplicator.SelectRepresentatives(entries, alreadyTaggedTypeIds, preferMra: true);

        AssertEqual(2, keep.Count, "Only one representative per rebar type");
        AssertTrue(keep.Contains(2), "Type 100 keeps the CanUseMra entry with BarCount 8");
        AssertTrue(keep.Contains(5), "Type 200 keeps the entry with the largest Area2D");
        AssertTrue(!keep.Contains(1), "Type 100 single bar without MRA is dropped");
        AssertTrue(!keep.Contains(3), "Type 100 lower BarCount MRA entry is dropped");
        AssertTrue(!keep.Contains(4), "Type 200 smaller Area2D entry is dropped");
        AssertTrue(!keep.Contains(6), "Already tagged type 300 is skipped");
        AssertEqual(4, skipped, "Skipped entry count");
    }

    // -----------------------------------------------------------------
    // Assertions (mirrors Program.cs so tests stay self-contained)
    // -----------------------------------------------------------------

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
            throw new Exception(
                $"{label}: expected {expected:F4} ± {tolerance:F4}, got {actual:F4}.");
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
