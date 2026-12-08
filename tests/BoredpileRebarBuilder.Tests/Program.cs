using System.IO;
using BoredpileRebarBuilder.Column.Core;
using BoredpileRebarBuilder.Column.Models;
using BoredpileRebarBuilder.Column.Services;
using BoredpileRebarBuilder.Core;
using BoredpileRebarBuilder.Models;
using BoredpileRebarBuilder.PedestalLrb.Core;
using BoredpileRebarBuilder.PedestalLrb.Models;
using BoredpileRebarBuilder.PedestalLrb.Services;
using BoredpileRebarBuilder.Pierhead.Core;
using BoredpileRebarBuilder.Pierhead.Models;
using BoredpileRebarBuilder.Pierhead.Services;
using BoredpileRebarBuilder.Pilecap.Core;
using BoredpileRebarBuilder.Pilecap.Models;
using BoredpileRebarBuilder.Pilecap.Services;
using BoredpileRebarBuilder.Services;

namespace BoredpileRebarBuilder.Tests;

internal static class Program
{
    private static int _failures;
    private static int _passed;

    private static int Main()
    {
        RunTest("1. HBR2 Dia 1800 default on BP1/BP3 counts and summary", TestHbr2DefaultCounts);
        RunTest("2. Top dowel AdjacentToMainBar and MidwayBetweenMainBars spacing", TestTopDowelPlacement);
        RunTest("3. Spiral radii, zone elevations, and stiffener ring bounds", TestSpiralsAndStiffener);
        RunTest("4. Stock length warning emitted for odd seg-6 bars > 12000 mm", TestStockLengthWarning);
        RunTest("5. AutoSplitByStockLength on 30m, 45m, and 53m piles", TestAutoSplitByStockLength);
        RunTest("6. PresetService save/load/export/import round-trip", TestPresetServiceRoundTrip);
        RunTest("7. HBR2 Dia 1800 PDA Test version (B1b, B2c, B3 head, B6 mesh)", TestHbr2PdaTestVersion);
        RunTest("8. HBR2-Pilecap-P147S default counts and breakdown (45 sets / 1020 bars)", TestPilecapP147SDefaultCounts);
        RunTest("9. Pilecap exact elevations, covers, hooks, and lap lengths", TestPilecapExactElevationsAndLaps);
        RunTest("10. Pilecap C6 shear tie cutout logic (with vs without piles/pier)", TestPilecapShearTieCutoutLogic);
        RunTest("11. Pilecap world-local rotation transform (90 deg and 37 deg)", TestPilecapWorldLocalRotationTransform);
        RunTest("12. Smaller pilecap (5000 x 5000 x 1800, 4 piles) bounds and validity", TestSmallerPilecapBoundsAndSegments);
        RunTest("13. PilecapPresetService JSON round-trip produces identical PilecapPlan", TestPilecapPresetServiceRoundTrip);
        RunTest("14. HBR2-Column-P147S default counts and Opsi B breakdown (48 sets / 2628 bars)", TestColumnP147SDefaultCounts);
        RunTest("15. Column exact geometry: rounded corner arcs, cover planes, outward L-foot, 50d lap, and contact splice shift", TestColumnExactGeometryAndSplices);
        RunTest("16. Column sharp rectangular host (CornerRadius = 0, 1200 x 1500 x 6000 mm)", TestColumnSharpRectangularHost);
        RunTest("17. Column world-local rotation transform (90 deg and 37 deg)", TestColumnWorldLocalRotationTransform);
        RunTest("18. Column auto-detected pilecap/pierhead embedment & shorter/taller height adaptation", TestColumnAutoDetectedEmbedmentAndTallSplit);
        RunTest("19. ColumnPresetService JSON round-trip and bundled presets\\HBR2-Column-P147S.json load", TestColumnPresetServiceRoundTripAndBundledJson);
        RunTest("20. HBR2-Pierhead-P147S default counts (51 sets / 542 bars / 18 marks)", TestPierheadP147SDefaultCounts);
        RunTest("21. Pierhead 3D analytical clear cover check across all 542 bars (>= 50 mm, 0 violations)", TestPierheadP147SClearCoverAllBars);
        RunTest("22. Pierhead estimated steel weight check (D19, D32, Total within CAD Barlist tolerance)", TestPierheadP147SEstimatedWeights);
        RunTest("23. Pierhead H6-1a & H6-1 hook alignment (8 single bars, X normal, +-Y hook sign)", TestPierheadH6HookAlignment);
        RunTest("24. Pierhead parametric scaling (8000/8400/3400 x 5000/3800 x 2800 mm, 0 cover violations)", TestPierheadParametricScaling);
        RunTest("25. PierheadPresetService JSON round-trip, bundled P147S JSON, and 400+ pier Batch CSV", TestPierheadPresetAndBatchCsv);
        RunTest("26. HBR2-PedestalLRB-P147S default counts (5 sets / 25 bars: B1 LRB, B2, B3, B4, B5)", TestPedestalLrbP147SDefaultCounts);
        RunTest("27. PedestalLRB exact coordinates, top clearances, embedment, and stirrup sizes", TestPedestalLrbExactCoordinates);
        RunTest("28. PedestalLRB world-local rotation transform (90 deg and 37 deg)", TestPedestalLrbWorldLocalTransform);
        RunTest("29. PedestalLRB parametric scaling on larger pedestal (1200 x 1400 x 350 mm)", TestPedestalLrbParametricScaling);
        RunTest("30. PedestalLrbPresetService JSON round-trip and bundled P147S JSON", TestPedestalLrbPresetRoundTrip);

        BridgeToolsTests.RunAll(RunTest);
        StructureViewRecipeTests.RunAll(RunTest);
        StructureViewLayoutAndSpliceTests.RunAll(RunTest);

        Console.WriteLine();
        if (_failures == 0)
        {
            Console.WriteLine($"ALL {_passed} TESTS PASSED.");
            return 0;
        }

        Console.Error.WriteLine($"{_failures} TEST(S) FAILED.");
        return 1;
    }

    private static void RunTest(string name, Action test)
    {
        try
        {
            test();
            _passed++;
            Console.WriteLine($"[PASS] {name}");
        }
        catch (Exception ex)
        {
            _failures++;
            Console.Error.WriteLine($"[FAIL] {name}: {ex.Message}");
        }
    }

    private static PileGeometryInfo CreateBp1Pile(double lengthMm = 53000.0)
    {
        double zTop = -2802.0;
        return new PileGeometryInfo
        {
            HostId = 1001,
            HostName = "BP1",
            Diameter_mm = 1800.0,
            ZTop_mm = zTop,
            ZBot_mm = zTop - lengthMm,
            CoverSide_mm = 75.0,
            CoverBot_mm = 75.0,
            CoverTop_mm = 40.0
        };
    }

    private static void TestHbr2DefaultCounts()
    {
        var pile = CreateBp1Pile(53000.0);
        var config = RebarConfig.CreateHbr2Dia1800Default();
        var plan = CageLayoutCalculator.Calculate(pile, config);

        AssertEqual(119, plan.Summary.TotalRebarSets, "TotalRebarSets");
        AssertEqual(135, plan.Summary.TotalBarCount, "TotalBarCount");
        AssertClose(792.85, plan.Summary.MainBarRadius_mm, 0.01, "MainBarRadius_mm");
        AssertClose(825.0, plan.Summary.SpiralOuterRadius_mm, 0.01, "SpiralOuterRadius_mm");

        var byType = plan.Summary.SetCountsByType;
        AssertEqual(64, byType["B1"], "B1 count");
        AssertEqual(32, byType["B1a"], "B1a count");
        AssertEqual(1, byType["B2"], "B2 count");
        AssertEqual(1, byType["B2a"], "B2a count");
        AssertEqual(1, byType["B2b"], "B2b count");
        AssertEqual(3, byType["B2d"], "B2d count");
        AssertEqual(1, byType["B3"], "B3 count");
        AssertEqual(16, byType["B5"], "B5 count");
        AssertTrue(plan.StiffenerRing != null, "StiffenerRing should not be null");
        AssertEqual(17, plan.StiffenerRing!.EstimatedQuantity, "B3 EstimatedQuantity");
        AssertTrue(plan.Summary.EstimatedTotalSteelMass_kg > 1000.0, "EstimatedTotalSteelMass_kg > 1000");
    }

    private static void TestTopDowelPlacement()
    {
        var pile = CreateBp1Pile(53000.0);
        var config = RebarConfig.CreateHbr2Dia1800Default();
        var planAdj = CageLayoutCalculator.Calculate(pile, config);

        AssertEqual(16, planAdj.TopDowels.Count, "Adjacent dowel count");
        foreach (var d in planAdj.TopDowels)
        {
            AssertClose(25.70, d.DistanceToNearestMainBar_mm, 0.05,
                $"Dowel {d.RingIndex} distance to main bar");
        }

        config.TopDowel.PlacementMode = TopDowelPlacementMode.MidwayBetweenMainBars;
        var planMid = CageLayoutCalculator.Calculate(pile, config);
        double stepDeg = 360.0 / config.Longitudinal.BarCount;
        double expectedChord = 2.0 * planMid.Summary.MainBarRadius_mm * Math.Sin((stepDeg * 0.5) * Math.PI / 180.0 * 0.5);

        AssertEqual(16, planMid.TopDowels.Count, "Midway dowel count");
        foreach (var d in planMid.TopDowels)
        {
            AssertClose(expectedChord, d.DistanceToNearestMainBar_mm, 0.1,
                $"Midway dowel {d.RingIndex} distance");
        }
    }

    private static void TestSpiralsAndStiffener()
    {
        var pile = CreateBp1Pile(53000.0);
        var config = RebarConfig.CreateHbr2Dia1800Default();
        var plan = CageLayoutCalculator.Calculate(pile, config);

        var b2 = plan.Spirals.Single(s => s.BarTypeName == "B2");
        var b2a = plan.Spirals.Single(s => s.BarTypeName == "B2a");
        var b2b = plan.Spirals.Single(s => s.BarTypeName == "B2b");

        AssertClose(825.0, b2.OuterRadius_mm, 0.01, "B2 OuterRadius");
        AssertClose(-6402.0, b2.ZStart_mm, 0.01, "B2 ZStart");
        AssertClose(-1202.0, b2.ZEnd_mm, 0.01, "B2 ZEnd");

        AssertClose(-35727.0, b2a.ZStart_mm, 0.01, "B2a ZStart");
        AssertClose(-6402.0, b2a.ZEnd_mm, 0.01, "B2a ZEnd");

        AssertClose(-55732.0, b2b.ZStart_mm, 0.01, "B2b ZStart");
        AssertClose(-35727.0, b2b.ZEnd_mm, 0.01, "B2b ZEnd");

        AssertTrue(plan.StiffenerRing != null, "StiffenerRing present");
        AssertClose(-53864.0, plan.StiffenerRing!.ZStart_mm, 0.01, "B3 ZStart");
        AssertClose(-2850.0, plan.StiffenerRing.ZEnd_mm, 0.01, "B3 ZEnd");
    }

    private static void TestStockLengthWarning()
    {
        var pile = CreateBp1Pile(53000.0);
        var config = RebarConfig.CreateHbr2Dia1800Default();
        var plan = CageLayoutCalculator.Calculate(pile, config);

        AssertTrue(
            plan.Warnings.Any(w => w.Contains("13625") && w.Contains("odd", StringComparison.OrdinalIgnoreCase)),
            $"Expected warning for 13625 mm odd bar, got: [{string.Join("; ", plan.Warnings)}]");
    }

    private static void TestAutoSplitByStockLength()
    {
        foreach (double len in new[] { 30000.0, 45000.0, 53000.0 })
        {
            var pile = CreateBp1Pile(len);
            var config = RebarConfig.CreateHbr2Dia1800Default();
            config.Longitudinal.SegmentationMode = LongitudinalSegmentationMode.AutoSplitByStockLength;

            var plan = CageLayoutCalculator.Calculate(pile, config);
            double zBase = pile.ZBot_mm + plan.EffectiveCoverBot_mm;
            double zTop = pile.ZTop_mm + config.Longitudinal.ProtrusionAboveTop_mm;

            AssertTrue(plan.MainBars.Count > 0, $"Pile {len}: MainBars should not be empty");
            foreach (var bar in plan.MainBars)
            {
                AssertTrue(bar.Length_mm <= config.Longitudinal.MaxStockLength_mm + 0.01,
                    $"Pile {len}: bar length {bar.Length_mm:F2} exceeds MaxStockLength {config.Longitudinal.MaxStockLength_mm}");
            }

            for (int ring = 0; ring < config.Longitudinal.BarCount; ring++)
            {
                var ringBars = plan.MainBars
                    .Where(b => b.RingIndex == ring)
                    .OrderBy(b => b.ZStart_mm)
                    .ToList();

                AssertClose(zBase, ringBars[0].ZStart_mm, 0.01, $"Pile {len} ring {ring} zBase");
                AssertClose(zTop, ringBars[^1].ZEnd_mm, 0.01, $"Pile {len} ring {ring} zTop");

                for (int k = 1; k < ringBars.Count; k++)
                {
                    double overlap = ringBars[k - 1].ZEnd_mm - ringBars[k].ZStart_mm;
                    AssertTrue(overlap >= config.Longitudinal.LapLength_mm - 0.01,
                        $"Pile {len} ring {ring} seg {k}: overlap {overlap:F2} < lap {config.Longitudinal.LapLength_mm}");
                }
            }
        }
    }

    private static void TestPresetServiceRoundTrip()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "BPBuilderTests_" + Guid.NewGuid().ToString("N"));
        try
        {
            var service = new PresetService(tempDir);
            service.EnsureDefaultPreset();

            var names = service.ListPresetNames();
            AssertTrue(names.Contains("HBR2-Dia1800-P147S"), "Default preset should be listed");
            AssertTrue(names.Contains("HBR2-Dia1800-P147S-PDA"), "Default PDA preset should be listed");

            var custom = RebarConfig.CreateHbr2Dia1800Default();
            custom.PresetName = "Test-Dia1500-Auto";
            custom.CoverSideOverride_mm = 80.0;
            custom.Longitudinal.SegmentationMode = LongitudinalSegmentationMode.AutoSplitByStockLength;
            custom.Longitudinal.BarCount = 12;
            custom.TopDowel.PlacementMode = TopDowelPlacementMode.MidwayBetweenMainBars;

            service.SavePreset(custom);
            var loaded = service.LoadPreset("Test-Dia1500-Auto");

            AssertEqual(custom.PresetName, loaded.PresetName, "PresetName");
            AssertClose(custom.CoverSideOverride_mm, loaded.CoverSideOverride_mm, 0.001, "CoverSideOverride_mm");
            AssertEqual(custom.Longitudinal.SegmentationMode, loaded.Longitudinal.SegmentationMode, "SegmentationMode");
            AssertEqual(custom.Longitudinal.BarCount, loaded.Longitudinal.BarCount, "BarCount");
            AssertEqual(custom.TopDowel.PlacementMode, loaded.TopDowel.PlacementMode, "PlacementMode");
            AssertEqual(custom.Longitudinal.CustomSegments.Count, loaded.Longitudinal.CustomSegments.Count, "CustomSegments.Count");

            string exportPath = Path.Combine(tempDir, "exported", "pile_export.json");
            service.ExportToFile(custom, exportPath);
            var imported = service.ImportFromFile(exportPath);

            AssertEqual(custom.PresetName, imported.PresetName, "Imported PresetName");
            AssertEqual(custom.SpiralZonesFromTop.Count, imported.SpiralZonesFromTop.Count, "SpiralZonesFromTop.Count");
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    private static void TestHbr2PdaTestVersion()
    {
        var pile = CreateBp1Pile(53000.0);
        var config = RebarConfig.CreateHbr2Dia1800PdaDefault();
        var plan = CageLayoutCalculator.Calculate(pile, config);

        // Total bars matches BP3 PDA Test exactly:
        // B1a(32) + B1(64) + B1b(16) + B2(1) + B2a(1) + B2b(1) + B2c(1) + B2d(3) + B3_main(18) + B3_head(3) + B5(16) + B6(22) = 178
        AssertEqual(178, plan.Summary.TotalBarCount, "PDA TotalBarCount");
        AssertEqual(159, plan.Summary.TotalRebarSets, "PDA TotalRebarSets");

        var byType = plan.Summary.SetCountsByType;
        AssertEqual(16, byType["B1b"], "B1b count");
        AssertEqual(1, byType["B2c"], "B2c count");
        AssertEqual(2, byType["B3"], "B3 set count (main + head)");
        AssertEqual(22, byType["B6"], "B6 mesh bar count (2x11)");

        // B1b geometry: Z=[-3852, -952], L=2900, adjacent to B5 (51.40 mm from B1 top)
        var b1bBars = plan.MainBars.Where(b => b.BarTypeName == "B1b").ToList();
        var b1TopBars = plan.MainBars.Where(b => b.BarTypeName == "B1" && b.SegmentIndex == 6).ToList();
        AssertEqual(16, b1bBars.Count, "B1b list count");
        foreach (var bar in b1bBars)
        {
            AssertClose(-3852.0, bar.ZStart_mm, 0.01, "B1b ZStart");
            AssertClose(-952.0, bar.ZEnd_mm, 0.01, "B1b ZEnd");
            double minDist = b1TopBars.Min(t => Math.Sqrt((bar.X_mm - t.X_mm) * (bar.X_mm - t.X_mm) + (bar.Y_mm - t.Y_mm) * (bar.Y_mm - t.Y_mm)));
            AssertClose(51.40, minDist, 0.15, $"B1b ring {bar.RingIndex} distance to B1");
        }

        // B2c head spiral: Z=[-3927, -952], H=2975, Pitch=250
        var b2c = plan.Spirals.Single(s => s.Role == "PdaHeadSpiral");
        AssertClose(-3927.0, b2c.ZStart_mm, 0.01, "B2c ZStart");
        AssertClose(-952.0, b2c.ZEnd_mm, 0.01, "B2c ZEnd");
        AssertClose(250.0, b2c.Pitch_mm, 0.01, "B2c Pitch");

        // B3 extended main (18 rings) + tight head (3 rings @ 50 mm, Z=[-1078, -978])
        AssertTrue(plan.StiffenerRing != null, "Main B3 present");
        AssertEqual(18, plan.StiffenerRing!.EstimatedQuantity, "Main B3 extended quantity");
        AssertClose(-1802.0, plan.StiffenerRing.ZEnd_mm, 0.01, "Main B3 extended ZEnd");

        AssertTrue(plan.PdaHeadStiffenerRing != null, "Head B3 present");
        AssertEqual(3, plan.PdaHeadStiffenerRing!.EstimatedQuantity, "Head B3 quantity");
        AssertTrue(plan.PdaHeadStiffenerRing.UseNumberWithSpacing, "Head B3 uses NumberWithSpacing");
        AssertClose(-1078.0, plan.PdaHeadStiffenerRing.ZStart_mm, 0.01, "Head B3 ZStart");
        AssertClose(-978.0, plan.PdaHeadStiffenerRing.ZEnd_mm, 0.01, "Head B3 ZEnd");

        // B6 2-way mesh: 11 X-dir @ -952.0 mm + 11 Y-dir @ -967.9 mm
        var layer0 = plan.HeadMeshBars.Where(m => m.LayerIndex == 0).ToList();
        var layer1 = plan.HeadMeshBars.Where(m => m.LayerIndex == 1).ToList();
        AssertEqual(11, layer0.Count, "B6 Layer 0 (X) count");
        AssertEqual(11, layer1.Count, "B6 Layer 1 (Y) count");
        AssertClose(-952.0, layer0[0].Z_mm, 0.01, "B6 Layer 0 Z");
        AssertClose(-967.9, layer1[0].Z_mm, 0.01, "B6 Layer 1 Z");
        AssertClose(1650.0, layer0[5].ChordLength_mm, 0.01, "B6 center chord length");
    }

    private static void TestPilecapP147SDefaultCounts()
    {
        var host = PilecapGeometryInfo.CreateHbr2P147SSample();
        var config = PilecapRebarConfig.CreateHbr2P147SDefault();
        var plan = PilecapLayoutCalculator.Calculate(host, config);

        AssertEqual(45, plan.TotalSets, "Pilecap TotalSets");
        AssertEqual(1020, plan.TotalBars, "Pilecap TotalBars");
        AssertEqual(0, plan.Warnings.Count, "Pilecap Warnings.Count");

        AssertEqual(76, plan.BarCountByType["C1"], "C1 bar count");
        AssertEqual(1, plan.SetCountByType["C1"], "C1 set count");

        AssertEqual(69, plan.BarCountByType["C2a"], "C2a bar count");
        AssertEqual(1, plan.SetCountByType["C2a"], "C2a set count");

        AssertEqual(69, plan.BarCountByType["C2b"], "C2b bar count");
        AssertEqual(1, plan.SetCountByType["C2b"], "C2b set count");

        AssertEqual(68, plan.BarCountByType["C3a"], "C3a bar count");
        AssertEqual(1, plan.SetCountByType["C3a"], "C3a set count");

        AssertEqual(68, plan.BarCountByType["C3b"], "C3b bar count");
        AssertEqual(1, plan.SetCountByType["C3b"], "C3b set count");

        AssertEqual(68, plan.BarCountByType["C3c"], "C3c bar count");
        AssertEqual(1, plan.SetCountByType["C3c"], "C3c set count");

        AssertEqual(76, plan.BarCountByType["C4"], "C4 bar count");
        AssertEqual(1, plan.SetCountByType["C4"], "C4 set count");

        AssertEqual(14, plan.BarCountByType["C5"], "C5 bar count");
        AssertEqual(2, plan.SetCountByType["C5"], "C5 set count");

        AssertEqual(14, plan.BarCountByType["C5a"], "C5a bar count");
        AssertEqual(2, plan.SetCountByType["C5a"], "C5a set count");

        AssertEqual(488, plan.BarCountByType["C6"], "C6 bar count");
        AssertEqual(30, plan.SetCountByType["C6"], "C6 set count");

        AssertEqual(10, plan.BarCountByType["C7"], "C7 bar count");
        AssertEqual(4, plan.SetCountByType["C7"], "C7 set count");
    }

    private static void TestPilecapExactElevationsAndLaps()
    {
        var host = PilecapGeometryInfo.CreateHbr2P147SSample();
        var config = PilecapRebarConfig.CreateHbr2P147SDefault();
        var plan = PilecapLayoutCalculator.Calculate(host, config);

        AssertClose(75.0, plan.EffectiveCoverTop_mm, 1e-6, "EffectiveCoverTop_mm");
        AssertClose(75.0, plan.EffectiveCoverBot_mm, 1e-6, "EffectiveCoverBot_mm");
        AssertClose(75.0, plan.EffectiveCoverSide_mm, 1e-6, "EffectiveCoverSide_mm");

        var c1 = plan.BarSets.Single(s => s.BarTypeName == "C1");
        var c2a = plan.BarSets.Single(s => s.BarTypeName == "C2a");
        var c2b = plan.BarSets.Single(s => s.BarTypeName == "C2b");
        var c3a = plan.BarSets.Single(s => s.BarTypeName == "C3a");
        var c3b = plan.BarSets.Single(s => s.BarTypeName == "C3b");
        var c3c = plan.BarSets.Single(s => s.BarTypeName == "C3c");
        var c4 = plan.BarSets.Single(s => s.BarTypeName == "C4");
        var c5South = plan.BarSets.Single(s => s.BarTypeName == "C5" && s.Role == "SideSkin-End-South");
        var c5aWest = plan.BarSets.Single(s => s.BarTypeName == "C5a" && s.Role == "SideSkin-Side-West");
        var c6Sets = plan.BarSets.Where(s => s.BarTypeName == "C6").ToList();
        var c7Sets = plan.BarSets.Where(s => s.BarTypeName == "C7").ToList();

        AssertClose(-82.95, c2a.PolylinePoints.Max(p => p.Z_mm), 0.01, "C2a top Z");
        AssertClose(-82.95, c2b.PolylinePoints.Max(p => p.Z_mm), 0.01, "C2b top Z");
        AssertClose(-98.85, c1.PolylinePoints.Max(p => p.Z_mm), 0.01, "C1 top Z");
        AssertClose(-2408.85, c3a.PolylinePoints.Min(p => p.Z_mm), 0.01, "C3a bot Z");
        AssertClose(-2408.85, c3b.PolylinePoints.Min(p => p.Z_mm), 0.01, "C3b bot Z");
        AssertClose(-2408.85, c3c.PolylinePoints.Min(p => p.Z_mm), 0.01, "C3c bot Z");
        AssertClose(-2376.55, c4.PolylinePoints.Min(p => p.Z_mm), 0.01, "C4 bot Z");

        AssertTrue(c6Sets.Count > 0, "C6 sets present");
        foreach (var c6 in c6Sets)
        {
            AssertClose(-3367.05, c6.PolylinePoints[0].X_mm, 0.01, $"{c6.Role} first X");
            AssertClose(-75.0, c6.PolylinePoints.Max(p => p.Z_mm), 0.01, $"{c6.Role} top Z");
            AssertClose(-2425.0, c6.PolylinePoints.Min(p => p.Z_mm), 0.01, $"{c6.Role} bot Z");
        }

        AssertEqual(4, c7Sets.Count, "C7 set count");
        foreach (var c7 in c7Sets)
        {
            AssertClose(-2475.0, c7.PolylinePoints.Min(p => p.Z_mm), 0.01, $"{c7.Role} bot Z");
            AssertClose(-87.7, c7.PolylinePoints.Max(p => p.Z_mm), 0.01, $"{c7.Role} top Z");
            AssertClose(90.0, c7.StartHookRotation_deg, 1e-6, $"{c7.Role} StartHookRotation_deg");
            AssertClose(270.0, c7.EndHookRotation_deg, 1e-6, $"{c7.Role} EndHookRotation_deg");
        }

        double c2Lap = c2b.PolylinePoints.Max(p => p.Y_mm) - c2a.PolylinePoints.Min(p => p.Y_mm);
        AssertClose(900.0, c2Lap, 0.01, "C2 lap length");

        double c3Lap = c3b.PolylinePoints.Max(p => p.Y_mm) - c3c.PolylinePoints.Min(p => p.Y_mm);
        AssertClose(1280.0, c3Lap, 0.01, "C3 lap length");

        double c5SouthTipY = c5South.PolylinePoints.Max(p => p.Y_mm);
        double c5aSouthEndY = c5aWest.PolylinePoints.Min(p => p.Y_mm);
        double c5Lap = c5SouthTipY - c5aSouthEndY;
        AssertClose(975.0, c5Lap, 0.01, "C5/C5a overlap length");
    }

    private static void TestPilecapShearTieCutoutLogic()
    {
        var sampleHost = PilecapGeometryInfo.CreateHbr2P147SSample();
        var config = PilecapRebarConfig.CreateHbr2P147SDefault();
        var samplePlan = PilecapLayoutCalculator.Calculate(sampleHost, config);

        AssertEqual(30, samplePlan.SetCountByType["C6"], "Sample 6-pile+pier C6 sets");
        AssertEqual(488, samplePlan.BarCountByType["C6"], "Sample 6-pile+pier C6 bars");

        var emptyHost = PilecapGeometryInfo.CreateHbr2P147SSample();
        emptyHost.DetectedPiles.Clear();
        emptyHost.DetectedPier = new DetectedPierFootprint { HasPier = false };

        var fullPlan = PilecapLayoutCalculator.Calculate(emptyHost, config);
        var fullC6Sets = fullPlan.BarSets.Where(s => s.BarTypeName == "C6").ToList();

        AssertEqual(36, fullPlan.SetCountByType["C6"], "0-pile+0-pier C6 sets");
        AssertEqual(864, fullPlan.BarCountByType["C6"], "0-pile+0-pier C6 bars (36 * 24)");
        foreach (var set in fullC6Sets)
        {
            AssertEqual(24, set.TotalSlotCount, $"{set.Role} TotalSlotCount");
            AssertEqual(0, set.ExcludedBarIndices.Count, $"{set.Role} ExcludedBarIndices.Count");
        }
    }

    private static void TestPilecapWorldLocalRotationTransform()
    {
        var localSamples = new[]
        {
            new LocalPoint3D(0.0, 0.0, 0.0),
            new LocalPoint3D(-3367.05, -5625.0, -75.0),
            new LocalPoint3D(3367.05, 5625.0, -2425.0),
            new LocalPoint3D(1250.0, -2885.0, -98.85)
        };

        foreach (double angleDeg in new[] { 90.0, 37.0 })
        {
            double rad = angleDeg * Math.PI / 180.0;
            double cos = Math.Cos(rad);
            double sin = Math.Sin(rad);

            var host = new PilecapGeometryInfo
            {
                OriginX_mm = 15250.0,
                OriginY_mm = -8400.0,
                OriginZ_mm = 3200.0,
                BasisXX = cos,
                BasisXY = sin,
                BasisXZ = 0.0,
                BasisYX = -sin,
                BasisYY = cos,
                BasisYZ = 0.0,
                BasisZX = 0.0,
                BasisZY = 0.0,
                BasisZZ = 1.0
            };

            var worldSamples = localSamples.Select(host.LocalToWorld).ToArray();
            for (int i = 0; i < localSamples.Length; i++)
            {
                for (int j = i + 1; j < localSamples.Length; j++)
                {
                    double localDist = Distance(localSamples[i], localSamples[j]);
                    double worldDist = Distance(worldSamples[i], worldSamples[j]);
                    AssertClose(localDist, worldDist, 1e-6, $"Angle {angleDeg} pairwise dist ({i},{j})");
                }
            }

            LocalVector3D wx = host.LocalToWorldVector(new LocalVector3D(1.0, 0.0, 0.0));
            LocalVector3D wy = host.LocalToWorldVector(new LocalVector3D(0.0, 1.0, 0.0));
            LocalVector3D wz = host.LocalToWorldVector(new LocalVector3D(0.0, 0.0, 1.0));

            AssertClose(0.0, Dot(wx, wy), 1e-6, $"Angle {angleDeg} dot(X,Y)");
            AssertClose(0.0, Dot(wx, wz), 1e-6, $"Angle {angleDeg} dot(X,Z)");
            AssertClose(0.0, Dot(wy, wz), 1e-6, $"Angle {angleDeg} dot(Y,Z)");
            AssertClose(1.0, Math.Sqrt(Dot(wx, wx)), 1e-6, $"Angle {angleDeg} |X|");
            AssertClose(1.0, Math.Sqrt(Dot(wy, wy)), 1e-6, $"Angle {angleDeg} |Y|");
            AssertClose(1.0, Math.Sqrt(Dot(wz, wz)), 1e-6, $"Angle {angleDeg} |Z|");
        }
    }

    private static void TestSmallerPilecapBoundsAndSegments()
    {
        var host = new PilecapGeometryInfo
        {
            HostId = 2001,
            HostName = "Pilecap-Small-5x5",
            WidthX_mm = 5000.0,
            LengthY_mm = 5000.0,
            HeightZ_mm = 1800.0,
            CoverTop_mm = 75.0,
            CoverBot_mm = 75.0,
            CoverSide_mm = 75.0,
            DetectedPiles = new List<DetectedPileFootprint>
            {
                new() { ElementId = 1, Name = "P1", LocalX_mm = -1500.0, LocalY_mm =  1500.0, Radius_mm = 600.0 },
                new() { ElementId = 2, Name = "P2", LocalX_mm =  1500.0, LocalY_mm =  1500.0, Radius_mm = 600.0 },
                new() { ElementId = 3, Name = "P3", LocalX_mm = -1500.0, LocalY_mm = -1500.0, Radius_mm = 600.0 },
                new() { ElementId = 4, Name = "P4", LocalX_mm =  1500.0, LocalY_mm = -1500.0, Radius_mm = 600.0 }
            },
            DetectedPier = new DetectedPierFootprint
            {
                HasPier = true,
                ElementId = 10,
                Name = "Pier-Small",
                MinX_mm = -600.0,
                MaxX_mm = 600.0,
                MinY_mm = -600.0,
                MaxY_mm = 600.0
            }
        };

        var config = PilecapRebarConfig.CreateHbr2P147SDefault();
        var plan = PilecapLayoutCalculator.Calculate(host, config);

        AssertTrue(plan.TotalSets > 0, "Small pilecap TotalSets > 0");
        AssertTrue(plan.TotalBars > 0, "Small pilecap TotalBars > 0");

        double halfW = host.WidthX_mm * 0.5;
        double halfL = host.LengthY_mm * 0.5;
        double minZ = -host.HeightZ_mm;

        foreach (var set in plan.BarSets)
        {
            AssertTrue(set.PolylinePoints.Count >= 2, $"{set.Role} has >= 2 polyline points");
            AssertTrue(set.ArrayLength_mm >= 0.0, $"{set.Role} non-negative ArrayLength_mm");

            for (int i = 0; i < set.PolylinePoints.Count; i++)
            {
                LocalPoint3D p = set.PolylinePoints[i];
                AssertTrue(p.X_mm >= -halfW - 1e-6 && p.X_mm <= halfW + 1e-6,
                    $"{set.Role} pt[{i}].X_mm ({p.X_mm:F2}) out of bounds [-{halfW}, {halfW}]");
                AssertTrue(p.Y_mm >= -halfL - 1e-6 && p.Y_mm <= halfL + 1e-6,
                    $"{set.Role} pt[{i}].Y_mm ({p.Y_mm:F2}) out of bounds [-{halfL}, {halfL}]");
                AssertTrue(p.Z_mm >= minZ - 1e-6 && p.Z_mm <= 1e-6,
                    $"{set.Role} pt[{i}].Z_mm ({p.Z_mm:F2}) out of bounds [{minZ}, 0]");

                if (i > 0)
                {
                    double segLen = Distance(set.PolylinePoints[i - 1], p);
                    AssertTrue(segLen > 1e-3, $"{set.Role} segment[{i - 1}->{i}] length {segLen:F4} must be positive");
                }
            }
        }
    }

    private static void TestPilecapPresetServiceRoundTrip()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "PilecapPresetTests_" + Guid.NewGuid().ToString("N"));
        try
        {
            var service = new PilecapPresetService(tempDir, null);
            service.EnsureDefaultPreset();

            var names = service.ListPresetNames();
            AssertTrue(names.Contains("HBR2-Pilecap-P147S"), "Default pilecap preset listed");

            var originalConfig = PilecapRebarConfig.CreateHbr2P147SDefault();
            originalConfig.PresetName = "RoundTrip-Pilecap-Test";
            originalConfig.ShearTie.PileClearance_mm = 75.0;
            originalConfig.SupportChair.Rows[0].Count = 4;

            service.SavePreset(originalConfig);
            var reloadedConfig = service.LoadPreset("RoundTrip-Pilecap-Test");

            var host = PilecapGeometryInfo.CreateHbr2P147SSample();
            var planOriginal = PilecapLayoutCalculator.Calculate(host, originalConfig);
            var planReloaded = PilecapLayoutCalculator.Calculate(host, reloadedConfig);

            AssertEqual(planOriginal.TotalSets, planReloaded.TotalSets, "Round-trip TotalSets");
            AssertEqual(planOriginal.TotalBars, planReloaded.TotalBars, "Round-trip TotalBars");
            AssertEqual(planOriginal.BarSets.Count, planReloaded.BarSets.Count, "Round-trip BarSets.Count");

            foreach (var kv in planOriginal.BarCountByType)
            {
                AssertEqual(kv.Value, planReloaded.BarCountByType[kv.Key], $"Round-trip BarCountByType[{kv.Key}]");
            }
            foreach (var kv in planOriginal.SetCountByType)
            {
                AssertEqual(kv.Value, planReloaded.SetCountByType[kv.Key], $"Round-trip SetCountByType[{kv.Key}]");
            }

            for (int i = 0; i < planOriginal.BarSets.Count; i++)
            {
                var a = planOriginal.BarSets[i];
                var b = planReloaded.BarSets[i];
                AssertEqual(a.Role, b.Role, $"Set[{i}].Role");
                AssertEqual(a.BarTypeName, b.BarTypeName, $"Set[{i}].BarTypeName");
                AssertEqual(a.ShapeName, b.ShapeName, $"Set[{i}].ShapeName");
                AssertClose(a.BarDiameter_mm, b.BarDiameter_mm, 1e-6, $"Set[{i}].BarDiameter_mm");
                AssertEqual(a.LayoutRule, b.LayoutRule, $"Set[{i}].LayoutRule");
                AssertClose(a.ArrayLength_mm, b.ArrayLength_mm, 1e-6, $"Set[{i}].ArrayLength_mm");
                AssertClose(a.Spacing_mm, b.Spacing_mm, 1e-6, $"Set[{i}].Spacing_mm");
                AssertEqual(a.FixedCount, b.FixedCount, $"Set[{i}].FixedCount");
                AssertEqual(a.TotalSlotCount, b.TotalSlotCount, $"Set[{i}].TotalSlotCount");
                AssertEqual(a.ActiveBarCount, b.ActiveBarCount, $"Set[{i}].ActiveBarCount");
                AssertEqual(a.ExcludedBarIndices.Count, b.ExcludedBarIndices.Count, $"Set[{i}].ExcludedBarIndices.Count");
                AssertEqual(a.PolylinePoints.Count, b.PolylinePoints.Count, $"Set[{i}].PolylinePoints.Count");
                for (int p = 0; p < a.PolylinePoints.Count; p++)
                {
                    AssertClose(a.PolylinePoints[p].X_mm, b.PolylinePoints[p].X_mm, 1e-6, $"Set[{i}].Pt[{p}].X");
                    AssertClose(a.PolylinePoints[p].Y_mm, b.PolylinePoints[p].Y_mm, 1e-6, $"Set[{i}].Pt[{p}].Y");
                    AssertClose(a.PolylinePoints[p].Z_mm, b.PolylinePoints[p].Z_mm, 1e-6, $"Set[{i}].Pt[{p}].Z");
                }
            }
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    private static void TestColumnP147SDefaultCounts()
    {
        var host = ColumnGeometryInfo.CreateHbr2P147SSample();
        var config = ColumnRebarConfig.CreateHbr2P147SDefault();
        var plan = ColumnLayoutCalculator.Calculate(host, config);

        AssertEqual(48, plan.TotalSets, "Column TotalSets");
        AssertEqual(2628, plan.TotalBars, "Column TotalBars");
        AssertEqual(0, plan.Warnings.Count, "Column Warnings.Count");

        AssertEqual(21, plan.BarCountByType["P1a"], "P1a bar count");
        AssertEqual(21, plan.BarCountByType["P1a-1"], "P1a-1 bar count");
        AssertEqual(21, plan.BarCountByType["P1a-2"], "P1a-2 bar count");
        AssertEqual(21, plan.BarCountByType["P1b"], "P1b bar count");
        AssertEqual(21, plan.BarCountByType["P1b-1"], "P1b-1 bar count");
        AssertEqual(21, plan.BarCountByType["P1b-2"], "P1b-2 bar count");

        AssertEqual(162, plan.BarCountByType["P2a"], "P2a bar count");
        AssertEqual(6, plan.SetCountByType["P2a"], "P2a set count");

        AssertEqual(260, plan.BarCountByType["P3"], "P3 bar count");
        AssertEqual(4, plan.SetCountByType["P3"], "P3 set count");

        AssertEqual(1040, plan.BarCountByType["P4"], "P4 bar count");
        AssertEqual(16, plan.SetCountByType["P4"], "P4 set count");

        AssertEqual(1040, plan.BarCountByType["P5"], "P5 bar count");
        AssertEqual(16, plan.SetCountByType["P5"], "P5 set count");
    }

    private static void TestColumnExactGeometryAndSplices()
    {
        var host = ColumnGeometryInfo.CreateHbr2P147SSample();
        var config = ColumnRebarConfig.CreateHbr2P147SDefault();
        var plan = ColumnLayoutCalculator.Calculate(host, config);

        AssertClose(50.0, plan.EffectiveCoverSide_mm, 1e-6, "EffectiveCoverSide_mm");
        AssertClose(150.0, plan.EffectiveHoopCornerRadius_mm, 1e-6, "EffectiveHoopCornerRadius_mm (rHoop)");

        // Long face ±X (P2a) cover plane xMain = 2500/2 - 50 - 19 - 32.3/2 = 1164.85
        var p2PosXTier1 = plan.BarSets.Single(s => s.Role == "MainLong-PosX-Tier1");
        AssertClose(1164.85, p2PosXTier1.Segments[1].Start.X_mm, 0.01, "xMain");
        AssertClose(1164.85 + 500.0 - 32.3 * 0.5, p2PosXTier1.Segments[0].Start.X_mm, 0.01, "Outward L-foot X on +X");
        AssertClose(-2361.2, p2PosXTier1.Segments[0].Start.Z_mm, 0.01, "MainLong bottom embedment Z");
        AssertClose(1615.0, p2PosXTier1.Segments[1].End.Z_mm, 0.01, "StarterTopZ (50d)");

        // Short face ±Y (P1a) cover plane yMain = 3000/2 - 50 - 19 - 32.3/2 = 1414.85
        var p1PosYTier1 = plan.BarSets.Single(s => s.Role == "MainShort-PosY-Tier1");
        AssertClose(1414.85, p1PosYTier1.Segments[1].Start.Y_mm, 0.01, "yMain");
        AssertClose(1414.85 + 500.0 - 32.3 * 0.5, p1PosYTier1.Segments[0].Start.Y_mm, 0.01, "Outward L-foot Y on +Y");
        AssertClose(-2342.5, p1PosYTier1.Segments[0].Start.Z_mm, 0.01, "MainShort bottom embedment Z");

        // Tier 2 contact splice shift = 32.3 mm along face tangent
        var p2PosXTier2 = plan.BarSets.Single(s => s.Role == "MainLong-PosX-Tier2");
        double shiftY = Math.Abs(p2PosXTier2.Segments[0].Start.Y_mm - p2PosXTier1.Segments[1].Start.Y_mm);
        AssertClose(32.3, shiftY, 0.01, "MainLong Tier 2 contact splice shift");

        var p1PosYTier2 = plan.BarSets.Single(s => s.Role == "MainShort-PosY-Tier2");
        double shiftX = Math.Abs(p1PosYTier2.Segments[0].Start.X_mm - p1PosYTier1.Segments[1].Start.X_mm);
        AssertClose(32.3, shiftX, 0.01, "MainShort Tier 2 contact splice shift");

        // 50d lap between Tier 1 and Tier 2, and between Tier 2 and Tier 3; top Z = 18000.0 mm
        double lap12 = p2PosXTier1.Segments[1].End.Z_mm - p2PosXTier2.Segments[0].Start.Z_mm;
        AssertClose(1615.0, lap12, 0.01, "Lap 1-2");
        var p2PosXTier3 = plan.BarSets.Single(s => s.Role == "MainLong-PosX-Tier3");
        double lap23 = p2PosXTier2.Segments[0].End.Z_mm - p2PosXTier3.Segments[0].Start.Z_mm;
        AssertClose(1615.0, lap23, 0.01, "Lap 2-3");
        AssertClose(18000.0, p2PosXTier3.Segments[0].End.Z_mm, 0.01, "MainLong top Z");

        // U-hoop planes: xHoop = 2500/2 - 50 - 19/2 = 1190.5, yHoop = 3000/2 - 50 - 19/2 = 1440.5
        // Rounded corner U-hoop has 5 segments (3 Line + 2 Arc)
        var hoopBottomPosY = plan.BarSets.First(s => s.GroupName == "BottomHoop");
        AssertEqual(5, hoopBottomPosY.Segments.Count, "Rounded U-hoop segment count");
        AssertEqual(3, hoopBottomPosY.Segments.Count(seg => seg.Kind == ColumnCurveKind.Line), "Rounded U-hoop Line count");
        AssertEqual(2, hoopBottomPosY.Segments.Count(seg => seg.Kind == ColumnCurveKind.Arc), "Rounded U-hoop Arc count");

        double maxAbsX = hoopBottomPosY.Segments.Max(seg => Math.Max(Math.Abs(seg.Start.X_mm), Math.Abs(seg.End.X_mm)));
        double maxAbsY = hoopBottomPosY.Segments.Max(seg => Math.Max(Math.Abs(seg.Start.Y_mm), Math.Abs(seg.End.Y_mm)));
        AssertClose(1190.5, maxAbsX, 0.01, "xHoop");
        AssertClose(1440.5, maxAbsY, 0.01, "yHoop");
    }

    private static void TestColumnSharpRectangularHost()
    {
        var host = new ColumnGeometryInfo
        {
            HostId = 3001,
            HostName = "Col-Sharp-1200x1500",
            FamilyName = "Rectangular Column",
            WidthX_mm = 1200.0,
            LengthY_mm = 1500.0,
            HeightZ_mm = 6000.0,
            CornerRadius_mm = 0.0,
            CoverSide_mm = 40.0,
            CoverTop_mm = 40.0,
            CoverBot_mm = 40.0
        };

        var config = ColumnRebarConfig.CreateHbr2P147SDefault();
        var plan = ColumnLayoutCalculator.Calculate(host, config);

        AssertTrue(plan.TotalSets > 0, "Sharp column TotalSets > 0");
        AssertTrue(plan.TotalBars > 0, "Sharp column TotalBars > 0");
        AssertClose(0.0, plan.EffectiveHoopCornerRadius_mm, 1e-6, "Sharp column EffectiveHoopCornerRadius_mm");

        var hoopSets = plan.BarSets.Where(s => s.GroupName is "BottomHoop" or "UpperHoop").ToList();
        AssertTrue(hoopSets.Count > 0, "Sharp column has hoop sets");
        foreach (var hoop in hoopSets)
        {
            AssertEqual(3, hoop.Segments.Count, $"{hoop.Role} has 3 segments");
            AssertEqual(3, hoop.Segments.Count(seg => seg.Kind == ColumnCurveKind.Line), $"{hoop.Role} has 3 Lines");
            AssertEqual(0, hoop.Segments.Count(seg => seg.Kind == ColumnCurveKind.Arc), $"{hoop.Role} has 0 Arcs");
        }

        foreach (var set in plan.BarSets)
        {
            AssertTrue(set.Segments.Count >= 1, $"{set.Role} has >= 1 segment");
            foreach (var seg in set.Segments)
            {
                AssertTrue(!double.IsNaN(seg.Start.X_mm) && !double.IsInfinity(seg.Start.X_mm), $"{set.Role} valid Start.X");
                AssertTrue(!double.IsNaN(seg.Start.Y_mm) && !double.IsInfinity(seg.Start.Y_mm), $"{set.Role} valid Start.Y");
                AssertTrue(!double.IsNaN(seg.Start.Z_mm) && !double.IsInfinity(seg.Start.Z_mm), $"{set.Role} valid Start.Z");
                AssertTrue(!double.IsNaN(seg.End.X_mm) && !double.IsInfinity(seg.End.X_mm), $"{set.Role} valid End.X");
                AssertTrue(!double.IsNaN(seg.End.Y_mm) && !double.IsInfinity(seg.End.Y_mm), $"{set.Role} valid End.Y");
                AssertTrue(!double.IsNaN(seg.End.Z_mm) && !double.IsInfinity(seg.End.Z_mm), $"{set.Role} valid End.Z");

                double len = ColumnDistance(seg.Start, seg.End);
                AssertTrue(len > 1e-3, $"{set.Role} segment length {len:F4} must be positive");
            }
        }
    }

    private static void TestColumnWorldLocalRotationTransform()
    {
        var localSamples = new[]
        {
            new ColumnPoint3D(0.0, 0.0, 0.0),
            new ColumnPoint3D(-1190.5, -1440.5, -2361.2),
            new ColumnPoint3D(1190.5, 1440.5, 15600.0),
            new ColumnPoint3D(1164.85, -1290.5, 18000.0)
        };

        foreach (double angleDeg in new[] { 90.0, 37.0 })
        {
            double rad = angleDeg * Math.PI / 180.0;
            double cos = Math.Cos(rad);
            double sin = Math.Sin(rad);

            var host = new ColumnGeometryInfo
            {
                OriginX_mm = 12340.0,
                OriginY_mm = -5670.0,
                OriginZ_mm = -1200.0,
                BasisXX = cos,
                BasisXY = sin,
                BasisXZ = 0.0,
                BasisYX = -sin,
                BasisYY = cos,
                BasisYZ = 0.0,
                BasisZX = 0.0,
                BasisZY = 0.0,
                BasisZZ = 1.0
            };

            var worldSamples = localSamples.Select(host.LocalToWorld).ToArray();
            for (int i = 0; i < localSamples.Length; i++)
            {
                for (int j = i + 1; j < localSamples.Length; j++)
                {
                    double localDist = ColumnDistance(localSamples[i], localSamples[j]);
                    double worldDist = ColumnDistance(worldSamples[i], worldSamples[j]);
                    AssertClose(localDist, worldDist, 1e-6, $"Column angle {angleDeg} pairwise dist ({i},{j})");
                }
            }

            ColumnVector3D wx = host.LocalToWorldVector(new ColumnVector3D(1.0, 0.0, 0.0));
            ColumnVector3D wy = host.LocalToWorldVector(new ColumnVector3D(0.0, 1.0, 0.0));
            ColumnVector3D wz = host.LocalToWorldVector(new ColumnVector3D(0.0, 0.0, 1.0));

            AssertClose(0.0, ColumnDot(wx, wy), 1e-6, $"Column angle {angleDeg} dot(X,Y)");
            AssertClose(0.0, ColumnDot(wx, wz), 1e-6, $"Column angle {angleDeg} dot(X,Z)");
            AssertClose(0.0, ColumnDot(wy, wz), 1e-6, $"Column angle {angleDeg} dot(Y,Z)");
            AssertClose(1.0, Math.Sqrt(ColumnDot(wx, wx)), 1e-6, $"Column angle {angleDeg} |X|");
            AssertClose(1.0, Math.Sqrt(ColumnDot(wy, wy)), 1e-6, $"Column angle {angleDeg} |Y|");
            AssertClose(1.0, Math.Sqrt(ColumnDot(wz, wz)), 1e-6, $"Column angle {angleDeg} |Z|");
        }
    }

    private static void TestColumnAutoDetectedEmbedmentAndTallSplit()
    {
        var host = ColumnGeometryInfo.CreateHbr2P147SSample();
        host.DetectedPilecapDepth_mm = 3000.0;
        host.DetectedPierheadHeight_mm = 2800.0;

        var config = ColumnRebarConfig.CreateHbr2P147SDefault();
        config.Longitudinal.UseDetectedPilecapForEmbedment = true;
        config.Longitudinal.PilecapBottomClearance_mm = 150.0; // expected bot Z = -(3000 - 150) = -2850.0
        config.Longitudinal.UseDetectedPierheadForTop = true;
        config.Longitudinal.PierheadTopClearance_mm = 120.0;   // expected top Z = 15600 + (2800 - 120) = 18280.0

        var autoPlan = ColumnLayoutCalculator.Calculate(host, config);
        var starter = autoPlan.BarSets.Single(s => s.Role == "MainLong-PosX-Tier1");
        AssertClose(-2850.0, starter.Segments[0].Start.Z_mm, 0.01, "Auto pilecap embedment Z");

        var topTier = autoPlan.BarSets
            .Where(s => s.Role.StartsWith("MainLong-PosX-Tier", StringComparison.Ordinal))
            .OrderBy(s => s.Segments.Max(seg => seg.End.Z_mm))
            .Last();
        AssertClose(18280.0, topTier.Segments.Max(seg => seg.End.Z_mm), 0.01, "Auto pierhead top Z");

        // Tall 25m column splits without exceeding MaxStockLength_mm
        var tallHost = ColumnGeometryInfo.CreateHbr2P147SSample();
        tallHost.HeightZ_mm = 25000.0;
        var tallConfig = ColumnRebarConfig.CreateHbr2P147SDefault();
        var tallPlan = ColumnLayoutCalculator.Calculate(tallHost, tallConfig);

        var tallTiers = tallPlan.BarSets
            .Where(s => s.Role.StartsWith("MainLong-PosX-Tier", StringComparison.Ordinal))
            .ToList();
        AssertTrue(tallTiers.Count >= 4, $"Tall 25m column should split into >= 4 tiers, got {tallTiers.Count}");
        foreach (var tier in tallTiers)
        {
            double zMin = tier.Segments.Min(seg => Math.Min(seg.Start.Z_mm, seg.End.Z_mm));
            double zMax = tier.Segments.Max(seg => Math.Max(seg.Start.Z_mm, seg.End.Z_mm));
            double totalVertLen = zMax - zMin;
            AssertTrue(totalVertLen <= tallConfig.Longitudinal.MaxStockLength_mm + 0.01,
                $"{tier.Role} vertical length {totalVertLen:F2} exceeds MaxStockLength {tallConfig.Longitudinal.MaxStockLength_mm}");
        }
    }

    private static void TestColumnPresetServiceRoundTripAndBundledJson()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "ColumnPresetTests_" + Guid.NewGuid().ToString("N"));
        try
        {
            var service = new ColumnPresetService(tempDir, null);
            service.EnsureDefaultPreset();

            var names = service.ListPresetNames();
            AssertTrue(names.Contains("HBR2-Column-P147S"), "Default column preset listed");

            var originalConfig = ColumnRebarConfig.CreateHbr2P147SDefault();
            originalConfig.PresetName = "RoundTrip-Column-Test";
            originalConfig.Longitudinal.UseDetectedPilecapForEmbedment = true;
            originalConfig.Transverse.UpperZone.Spacing_mm = 250.0;

            service.SavePreset(originalConfig);
            var reloadedConfig = service.LoadPreset("RoundTrip-Column-Test");

            var host = ColumnGeometryInfo.CreateHbr2P147SSample();
            var planOriginal = ColumnLayoutCalculator.Calculate(host, originalConfig);
            var planReloaded = ColumnLayoutCalculator.Calculate(host, reloadedConfig);

            AssertEqual(planOriginal.TotalSets, planReloaded.TotalSets, "Column round-trip TotalSets");
            AssertEqual(planOriginal.TotalBars, planReloaded.TotalBars, "Column round-trip TotalBars");
            AssertEqual(planOriginal.BarSets.Count, planReloaded.BarSets.Count, "Column round-trip BarSets.Count");

            foreach (var kv in planOriginal.BarCountByType)
            {
                AssertEqual(kv.Value, planReloaded.BarCountByType[kv.Key], $"Column round-trip BarCountByType[{kv.Key}]");
            }
            foreach (var kv in planOriginal.SetCountByType)
            {
                AssertEqual(kv.Value, planReloaded.SetCountByType[kv.Key], $"Column round-trip SetCountByType[{kv.Key}]");
            }

            // Locate and import bundled presets\HBR2-Column-P147S.json from repo
            string? bundledPath = null;
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            for (int i = 0; i < 8 && dir != null; i++)
            {
                string candidate = Path.Combine(dir.FullName, "presets", "HBR2-Column-P147S.json");
                if (File.Exists(candidate))
                {
                    bundledPath = candidate;
                    break;
                }
                dir = dir.Parent;
            }

            AssertTrue(bundledPath != null, "Bundled presets\\HBR2-Column-P147S.json must exist in repo");
            var bundledConfig = service.ImportFromFile(bundledPath!);
            var bundledPlan = ColumnLayoutCalculator.Calculate(host, bundledConfig);
            AssertEqual(48, bundledPlan.TotalSets, "Bundled HBR2-Column-P147S.json TotalSets");
            AssertEqual(2628, bundledPlan.TotalBars, "Bundled HBR2-Column-P147S.json TotalBars");
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    private static double ColumnDistance(ColumnPoint3D a, ColumnPoint3D b)
    {
        double dx = a.X_mm - b.X_mm;
        double dy = a.Y_mm - b.Y_mm;
        double dz = a.Z_mm - b.Z_mm;
        return Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    private static double ColumnDot(ColumnVector3D a, ColumnVector3D b)
    {
        return a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    }

    private static double Distance(LocalPoint3D a, LocalPoint3D b)
    {
        double dx = a.X_mm - b.X_mm;
        double dy = a.Y_mm - b.Y_mm;
        double dz = a.Z_mm - b.Z_mm;
        return Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    private static double Dot(LocalVector3D a, LocalVector3D b)
    {
        return a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    }

    private static void AssertEqual<T>(T expected, T actual, string label)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception($"{label}: expected '{expected}', got '{actual}'.");
    }

    private static void AssertClose(double expected, double actual, double tolerance, string label)
    {
        if (Math.Abs(expected - actual) > tolerance)
            throw new Exception($"{label}: expected {expected:F4} ± {tolerance:F4}, got {actual:F4}.");
    }

    private static void AssertTrue(bool condition, string message)
    {
        if (!condition)
            throw new Exception(message);
    }

    private static void TestPierheadP147SDefaultCounts()
    {
        var geom = PierheadGeometryInfo.CreateHbr2P147SSample();
        var cfg = PierheadRebarConfig.CreateHbr2P147SDefault();
        var plan = PierheadLayoutCalculator.Calculate(geom, cfg);

        AssertEqual(51, plan.TotalSets, "Pierhead TotalSets");
        AssertEqual(26, plan.VaryingSets, "Pierhead VaryingSets");
        AssertEqual(15, plan.UniformSets, "Pierhead UniformSets");
        AssertEqual(10, plan.SingleSets, "Pierhead SingleSets");
        AssertEqual(542, plan.TotalBars, "Pierhead TotalBars");
        AssertEqual(18, plan.MarkSummaries.Count, "Pierhead MarkSummaries.Count");
        AssertEqual(0, plan.Warnings.Count, "Pierhead Warnings.Count");

        var expectedCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["H1-1"] = 19,
            ["H1a"] = 48,
            ["H1-2a"] = 2,
            ["H1-2b"] = 24,
            ["H1-2c"] = 19,
            ["H2-1"] = 34,
            ["H2-2"] = 14,
            ["H3"] = 24,
            ["H4-1"] = 12,
            ["H4-2"] = 18,
            ["H4a-1"] = 12,
            ["H4a-2"] = 20,
            ["H5a"] = 12,
            ["H5b"] = 18,
            ["H6-1"] = 96,
            ["H6-1a"] = 8,
            ["H6-2"] = 76,
            ["H7"] = 86
        };

        var byMark = plan.MarkSummaries.ToDictionary(m => m.Mark, m => m.Bars, StringComparer.OrdinalIgnoreCase);
        foreach (var kv in expectedCounts)
        {
            AssertTrue(byMark.ContainsKey(kv.Key), $"Missing mark {kv.Key}");
            AssertEqual(kv.Value, byMark[kv.Key], $"Mark {kv.Key} bar count");
        }
    }

    private static void TestPierheadP147SClearCoverAllBars()
    {
        var geom = PierheadGeometryInfo.CreateHbr2P147SSample();
        var cfg = PierheadRebarConfig.CreateHbr2P147SDefault();
        var plan = PierheadLayoutCalculator.Calculate(geom, cfg);

        AssertEqual(0, plan.CoverViolationCount, "Pierhead CoverViolationCount");
        AssertTrue(plan.MinClearCoverMm >= 50.0 - 1e-6, $"Pierhead MinClearCoverMm ({plan.MinClearCoverMm:F2}) < 50.0");

        int checkedBars = 0;
        foreach (PierheadRebarSetSpec set in plan.Sets)
        {
            double barRadius = set.Diameter_mm * 0.5;
            if (set.Kind == PierheadSetKind.Varying)
            {
                foreach (PierheadBarCurve curve in set.Curves)
                {
                    checkedBars++;
                    VerifyCurveCover(geom, set.Role, curve, barRadius, 50.0);
                }
            }
            else if (set.Kind == PierheadSetKind.Single)
            {
                checkedBars++;
                VerifyCurveCover(geom, set.Role, set.Curves[0], barRadius, 50.0);
            }
            else
            {
                double normLen = set.NormalDir.Length;
                Point3Mm unitNorm = normLen > 1e-9
                    ? new Point3Mm(set.NormalDir.X / normLen, set.NormalDir.Y / normLen, set.NormalDir.Z / normLen)
                    : new Point3Mm(1.0, 0.0, 0.0);

                for (int i = 0; i < set.ArrayCount; i++)
                {
                    checkedBars++;
                    double offset = set.ArrayCount > 1
                        ? set.ArrayLength_mm * i / (set.ArrayCount - 1)
                        : 0.0;
                    Point3Mm delta = unitNorm * offset;
                    var shifted = new PierheadBarCurve
                    {
                        Points = set.Curves[0].Points.Select(p => p + delta).ToList()
                    };
                    VerifyCurveCover(geom, $"{set.Role}[{i}]", shifted, barRadius, 50.0);
                }
            }
        }

        AssertEqual(542, checkedBars, "Total bars checked for 3D analytical clear cover");
    }

    private static void VerifyCurveCover(PierheadGeometryInfo geom, string label, PierheadBarCurve curve, double barRadius, double minRequired)
    {
        AssertTrue(curve.Points.Count >= 2, $"{label} curve has >= 2 points");
        for (int i = 0; i < curve.Points.Count; i++)
        {
            Point3Mm p = curve.Points[i];
            double cc = geom.ClearCoverMm(p.X, p.Y, p.Z, barRadius);
            AssertTrue(cc >= minRequired - 1e-6, $"{label} pt[{i}] ({p.X:F1},{p.Y:F1},{p.Z:F1}) clear cover {cc:F2} < {minRequired:F1}");

            if (i > 0)
            {
                Point3Mm mid = new((curve.Points[i - 1].X + p.X) * 0.5, (curve.Points[i - 1].Y + p.Y) * 0.5, (curve.Points[i - 1].Z + p.Z) * 0.5);
                double midCc = geom.ClearCoverMm(mid.X, mid.Y, mid.Z, barRadius);
                AssertTrue(midCc >= minRequired - 1e-6, $"{label} mid[{i - 1}->{i}] clear cover {midCc:F2} < {minRequired:F1}");
            }
        }
    }

    private static void TestPierheadP147SEstimatedWeights()
    {
        var geom = PierheadGeometryInfo.CreateHbr2P147SSample();
        var cfg = PierheadRebarConfig.CreateHbr2P147SDefault();
        var plan = PierheadLayoutCalculator.Calculate(geom, cfg);

        double d19Err = Math.Abs(plan.EstimatedD19Kg - 5006.2) / 5006.2;
        double d32Err = Math.Abs(plan.EstimatedD32Kg - 2027.6) / 2027.6;
        double totalErr = Math.Abs(plan.EstimatedTotalKg - 7033.8) / 7033.8;

        AssertTrue(d19Err <= 0.015, $"D19 weight {plan.EstimatedD19Kg:F1} kg differs from 5006.2 kg by {d19Err * 100:F2}% (> 1.5%)");
        AssertTrue(d32Err <= 0.030, $"D32 weight {plan.EstimatedD32Kg:F1} kg differs from 2027.6 kg by {d32Err * 100:F2}% (> 3.0%)");
        AssertTrue(totalErr <= 0.015, $"Total weight {plan.EstimatedTotalKg:F1} kg differs from 7033.8 kg by {totalErr * 100:F2}% (> 1.5%)");
    }

    private static void TestPierheadH6HookAlignment()
    {
        var geom = PierheadGeometryInfo.CreateHbr2P147SSample();
        var cfg = PierheadRebarConfig.CreateHbr2P147SDefault();
        var plan = PierheadLayoutCalculator.Calculate(geom, cfg);

        var h6_1 = plan.Sets.Where(s => s.Mark == "H6-1").ToList();
        var h6_1a = plan.Sets.Where(s => s.Mark == "H6-1a").ToList();

        AssertEqual(8, h6_1.Count, "H6-1 set count");
        AssertEqual(8, h6_1a.Count, "H6-1a set count");

        foreach (PierheadRebarSetSpec s in h6_1a)
        {
            AssertEqual(PierheadSetKind.Single, s.Kind, $"{s.Role} Kind");
            AssertEqual(1, s.ArrayCount, $"{s.Role} ArrayCount");
            AssertClose(1.0, Math.Abs(s.NormalDir.X), 1e-6, $"{s.Role} NormalDir.X");
            AssertClose(0.0, s.NormalDir.Y, 1e-6, $"{s.Role} NormalDir.Y");
            AssertClose(0.0, s.NormalDir.Z, 1e-6, $"{s.Role} NormalDir.Z");

            double y = s.Curves[0].Points[0].Y;
            int expectedSign = y < 0 ? 1 : -1;
            AssertEqual(expectedSign, s.PreferredHookYSign, $"{s.Role} PreferredHookYSign");

            PierheadRebarSetSpec? matchingH61 = h6_1.FirstOrDefault(h =>
                Math.Abs(h.Curves[0].Points[0].Y - y) < 1e-3 &&
                Math.Sign(h.Curves[0].Points[0].X) == Math.Sign(s.Curves[0].Points[0].X));
            AssertTrue(matchingH61 != null, $"Matching H6-1 set for {s.Role}");
            AssertEqual(matchingH61!.PreferredHookYSign, s.PreferredHookYSign, $"{s.Role} PreferredHookYSign matches H6-1");
            AssertClose(matchingH61.NormalDir.X, s.NormalDir.X, 1e-6, $"{s.Role} NormalDir.X matches H6-1");
        }
    }

    private static void TestPierheadParametricScaling()
    {
        var geom = new PierheadGeometryInfo
        {
            HostElementId = 9001,
            HostName = "Pierhead-Large-8400",
            PierTag = "P200",
            TopWidthX_mm = 8000.0,
            MidWidthX_mm = 8400.0,
            BottomWidthX_mm = 3400.0,
            TopWidthY_mm = 5000.0,
            BottomWidthY_mm = 3800.0,
            TotalHeight_mm = 2800.0,
            UpperBlockHeight_mm = 1100.0,
            LowerHaunchHeight_mm = 1700.0
        };
        var cfg = PierheadRebarConfig.CreateHbr2P147SDefault();
        var plan = PierheadLayoutCalculator.Calculate(geom, cfg);

        AssertEqual(51, plan.TotalSets, "Scaled pierhead TotalSets");
        AssertEqual(542, plan.TotalBars, "Scaled pierhead TotalBars");
        AssertEqual(0, plan.CoverViolationCount, "Scaled pierhead CoverViolationCount");
        AssertTrue(plan.MinClearCoverMm >= 50.0 - 1e-6, $"Scaled pierhead MinClearCoverMm ({plan.MinClearCoverMm:F2}) < 50.0");

        foreach (PierheadRebarSetSpec set in plan.Sets)
        {
            AssertTrue(set.Curves.Count > 0, $"{set.Role} has curves");
            foreach (PierheadBarCurve curve in set.Curves)
            {
                AssertTrue(curve.TotalLengthMm() > 100.0, $"{set.Role} curve length must be > 100 mm");
            }
        }
    }

    private static void TestPierheadPresetAndBatchCsv()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "PierheadPresetTests_" + Guid.NewGuid().ToString("N"));
        try
        {
            var service = new PierheadPresetService(tempDir, null);
            service.EnsureDefaultPreset();

            var names = service.ListPresetNames();
            AssertTrue(names.Contains("HBR2-Pierhead-P147S"), "Default pierhead preset listed");

            // Locate bundled presets\HBR2-Pierhead-P147S.json in repo
            string? bundledPath = null;
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            for (int i = 0; i < 8 && dir != null; i++)
            {
                string candidate = Path.Combine(dir.FullName, "presets", "HBR2-Pierhead-P147S.json");
                if (File.Exists(candidate))
                {
                    bundledPath = candidate;
                    break;
                }
                dir = dir.Parent;
            }

            AssertTrue(bundledPath != null, "Bundled presets\\HBR2-Pierhead-P147S.json must exist in repo");
            PierheadRebarConfig bundledCfg = service.ImportFromFile(bundledPath!);
            PierheadRebarConfig defaultCfg = PierheadRebarConfig.CreateHbr2P147SDefault();

            var geom = PierheadGeometryInfo.CreateHbr2P147SSample();
            PierheadPlan bundledPlan = PierheadLayoutCalculator.Calculate(geom, bundledCfg);
            PierheadPlan defaultPlan = PierheadLayoutCalculator.Calculate(geom, defaultCfg);

            AssertEqual(defaultPlan.TotalSets, bundledPlan.TotalSets, "Bundled vs Default TotalSets");
            AssertEqual(defaultPlan.TotalBars, bundledPlan.TotalBars, "Bundled vs Default TotalBars");
            AssertClose(defaultPlan.EstimatedTotalKg, bundledPlan.EstimatedTotalKg, 0.01, "Bundled vs Default EstimatedTotalKg");

            // Round-trip save & load
            bundledCfg.PresetName = "Custom-Pierhead-Test";
            service.SavePreset(bundledCfg);
            PierheadRebarConfig reloaded = service.LoadPreset("Custom-Pierhead-Test");
            AssertEqual("Custom-Pierhead-Test", reloaded.PresetName, "Reloaded PresetName");
            AssertClose(defaultCfg.D19SeismicHookLength_mm, reloaded.D19SeismicHookLength_mm, 1e-6, "Reloaded D19SeismicHookLength_mm");
            AssertEqual(defaultCfg.MarkConfigs.Count, reloaded.MarkConfigs.Count, "Reloaded MarkConfigs.Count");

            // 400+ pier Batch CSV manifest test
            string csvPath = Path.Combine(tempDir, "batch_405_piers.csv");
            PierheadPresetService.WriteSampleBatchCsv(csvPath, 405);
            List<PierheadBatchEntry> entries = PierheadPresetService.LoadBatchCsv(csvPath);
            AssertEqual(405, entries.Count, "Batch CSV 405 entries");
            AssertEqual("P141S", entries[0].PierName, "First batch entry PierName");
            AssertEqual("HBR2-Pierhead-P147S", entries[0].PresetName, "First batch entry PresetName");
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    private static PedestalLrbGeometryInfo CreatePedestalP147S(double lx = 900.0, double wy = 1150.0, double hz = 238.0)
    {
        return new PedestalLrbGeometryInfo
        {
            HostId = 1590177,
            HostName = "Pedestal-P147S-KI",
            CategoryName = "Structural Foundations",
            TypeName = "Pedestal-P147S-KI",
            LengthX_mm = lx,
            WidthY_mm = wy,
            HeightZ_mm = hz,
            CoverSide_mm = 50.0,
            CoverTop_mm = 50.0,
            CoverBot_mm = 50.0
        };
    }

    private static void TestPedestalLrbP147SDefaultCounts()
    {
        var geom = CreatePedestalP147S();
        var cfg = PedestalLrbRebarConfig.CreateHbr2P147SDefault();
        PedestalLrbPlan plan = PedestalLrbLayoutCalculator.Calculate(geom, cfg);

        AssertEqual(5, plan.TotalSets, "Pedestal TotalSets");
        AssertEqual(25, plan.TotalBars, "Pedestal TotalBars");

        var byType = plan.BreakdownByType();
        AssertEqual(8, byType["B1 LRB"].Bars, "B1 LRB bars");
        AssertEqual(11, byType["B2"].Bars, "B2 bars");
        AssertEqual(2, byType["B3"].Bars, "B3 bars");
        AssertEqual(2, byType["B4"].Bars, "B4 bars");
        AssertEqual(2, byType["B5"].Bars, "B5 bars");
        AssertTrue(plan.EstimatedTotalMass_kg > 100.0, "Pedestal mass > 100 kg");
    }

    private static void TestPedestalLrbExactCoordinates()
    {
        var geom = CreatePedestalP147S();
        var cfg = PedestalLrbRebarConfig.CreateHbr2P147SDefault();
        PedestalLrbPlan plan = PedestalLrbLayoutCalculator.Calculate(geom, cfg);

        PedestalLrbBarSetPlan b1 = plan.BarSets.Single(s => s.BarTypeName == "B1 LRB");
        AssertClose(742.8, b1.ArrayLength_mm, 0.1, "B1 ArrayLength_mm");
        AssertClose(159.5, b1.Segments[0].End.Z_mm, 0.1, "B1 zTop");
        AssertClose(-516.0, b1.Segments[0].Start.Z_mm, 0.1, "B1 zBot embedment");
        AssertClose(1031.0, Math.Abs(b1.Segments[1].End.Y_mm - b1.Segments[1].Start.Y_mm), 0.1, "B1 span Y");

        PedestalLrbBarSetPlan b2 = plan.BarSets.Single(s => s.BarTypeName == "B2");
        AssertClose(999.1, b2.ArrayLength_mm, 0.1, "B2 ArrayLength_mm");
        AssertClose(170.5, b2.Segments[0].End.Z_mm, 0.1, "B2 zTop");
        AssertClose(-524.9, b2.Segments[0].Start.Z_mm, 0.1, "B2 zBot embedment");

        PedestalLrbBarSetPlan b3 = plan.BarSets.Single(s => s.BarTypeName == "B3");
        AssertClose(8.0, b3.Segments[0].Start.Z_mm, 0.1, "B3 z0");
        AssertClose(100.0, b3.Spacing_mm, 0.1, "B3 spacing");
        AssertClose(800.0 - 15.9, b3.Segments[1].Start.X_mm - b3.Segments[0].Start.X_mm, 0.1, "B3 centerline X");
    }

    private static void TestPedestalLrbWorldLocalTransform()
    {
        double angleRad = 37.0 * Math.PI / 180.0;
        var geom = CreatePedestalP147S();
        geom.OriginX_ft = 10.0;
        geom.OriginY_ft = 20.0;
        geom.OriginZ_ft = 5.0;
        geom.BasisX = new PedestalLrbVector3D(Math.Cos(angleRad), Math.Sin(angleRad), 0);
        geom.BasisY = new PedestalLrbVector3D(-Math.Sin(angleRad), Math.Cos(angleRad), 0);
        geom.BasisZ = new PedestalLrbVector3D(0, 0, 1);

        var p = new PedestalLrbPoint3D(304.8, 0.0, 304.8);
        var (wx, wy, wz) = geom.LocalToWorldFeet(p);
        AssertClose(10.0 + Math.Cos(angleRad), wx, 1e-6, "Rotated X_ft");
        AssertClose(20.0 + Math.Sin(angleRad), wy, 1e-6, "Rotated Y_ft");
        AssertClose(6.0, wz, 1e-6, "Rotated Z_ft");

        PedestalLrbVector3D wv = geom.LocalToWorldVector(new PedestalLrbVector3D(-1, 0, 0));
        AssertClose(-Math.Cos(angleRad), wv.X, 1e-6, "Rotated normal X");
        AssertClose(-Math.Sin(angleRad), wv.Y, 1e-6, "Rotated normal Y");
    }

    private static void TestPedestalLrbParametricScaling()
    {
        var geom = CreatePedestalP147S(lx: 1200.0, wy: 1400.0, hz: 350.0);
        var cfg = PedestalLrbRebarConfig.CreateHbr2P147SDefault();
        PedestalLrbPlan plan = PedestalLrbLayoutCalculator.Calculate(geom, cfg);

        PedestalLrbBarSetPlan b3 = plan.BarSets.Single(s => s.BarTypeName == "B3");
        double b3CenterX = b3.Segments[1].Start.X_mm - b3.Segments[0].Start.X_mm;
        AssertClose(1100.0 - 15.9, b3CenterX, 0.1, "Scaled B3 centerline X");

        PedestalLrbBarSetPlan b4 = plan.BarSets.Single(s => s.BarTypeName == "B4");
        double b4OuterX = (b4.Segments[1].Start.X_mm - b4.Segments[0].Start.X_mm) + b4.BarDiameter_mm;
        AssertClose(1100.0 * (435.1 / 800.0), b4OuterX, 0.2, "Scaled B4 outer X");
    }

    private static void TestPedestalLrbPresetRoundTrip()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "pedestal_lrb_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            var svc = new PedestalLrbPresetService(tempDir);
            svc.EnsureDefaultPreset();
            var names = svc.ListPresetNames();
            AssertTrue(names.Contains("HBR2-PedestalLRB-P147S"), "Default Pedestal LRB preset listed");

            string? bundledPath = null;
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            for (int i = 0; i < 8 && dir != null; i++)
            {
                string candidate = Path.Combine(dir.FullName, "presets", "HBR2-PedestalLRB-P147S.json");
                if (File.Exists(candidate))
                {
                    bundledPath = candidate;
                    break;
                }
                dir = dir.Parent;
            }
            AssertTrue(bundledPath != null, "Bundled presets\\HBR2-PedestalLRB-P147S.json exists");

            PedestalLrbRebarConfig loaded = svc.ImportFromFile(bundledPath!);
            PedestalLrbPlan p1 = PedestalLrbLayoutCalculator.Calculate(CreatePedestalP147S(), PedestalLrbRebarConfig.CreateHbr2P147SDefault());
            PedestalLrbPlan p2 = PedestalLrbLayoutCalculator.Calculate(CreatePedestalP147S(), loaded);

            AssertEqual(p1.TotalSets, p2.TotalSets, "Bundled TotalSets");
            AssertEqual(p1.TotalBars, p2.TotalBars, "Bundled TotalBars");
            AssertClose(p1.EstimatedTotalMass_kg, p2.EstimatedTotalMass_kg, 0.01, "Bundled Mass");
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }
}
