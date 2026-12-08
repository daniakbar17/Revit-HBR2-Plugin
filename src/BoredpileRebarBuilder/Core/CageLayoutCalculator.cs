using BoredpileRebarBuilder.Models;

namespace BoredpileRebarBuilder.Core;

/// <summary>
/// Pure C# geometric layout calculator for bored pile rebar cages.
/// All linear dimensions are in millimetres and angles are in degrees.
/// </summary>
public static class CageLayoutCalculator
{
    private const double SteelDensityKgPerM3 = 7850.0;
    private const double BottomSpiralExtension_mm = 5.0;
    private const double StockLengthTolerance_mm = 50.0;

    /// <summary>
    /// Computes the complete rebar cage plan for a single bored pile host.
    /// </summary>
    public static CagePlan Calculate(PileGeometryInfo pile, RebarConfig config)
    {
        ArgumentNullException.ThrowIfNull(pile);
        ArgumentNullException.ThrowIfNull(config);

        if (pile.Diameter_mm <= 0)
            throw new ArgumentOutOfRangeException(nameof(pile), "Pile diameter must be positive.");
        if (config.Longitudinal.BarCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(config), "Longitudinal bar count must be positive.");

        var plan = new CagePlan
        {
            Pile = pile
        };

        double coverSide = config.UseHostCoverParameters && pile.CoverSide_mm > 0
            ? pile.CoverSide_mm
            : config.CoverSideOverride_mm;
        double coverBot = config.UseHostCoverParameters && pile.CoverBot_mm > 0
            ? pile.CoverBot_mm
            : config.CoverBotOverride_mm;

        plan.EffectiveCoverSide_mm = coverSide;
        plan.EffectiveCoverBot_mm = coverBot;

        double rOuterSpiral = pile.Radius_mm - coverSide;
        double rMain = rOuterSpiral - config.Longitudinal.SpiralAllowance_mm - config.Longitudinal.BarDiameter_mm * 0.5;
        double rDowel = rMain;

        if (rMain <= 0)
            throw new InvalidOperationException($"Computed main bar radius ({rMain:F2} mm) is not positive.");

        double zBase = pile.ZBot_mm + coverBot;
        double zProtrudeTop = pile.ZTop_mm + config.Longitudinal.ProtrusionAboveTop_mm;
        double stepDeg = 360.0 / config.Longitudinal.BarCount;
        double dThetaSplice_deg = (config.Longitudinal.SpliceShiftDiameter_mm / rMain) * (180.0 / Math.PI);

        var spliceElevations = new List<double>();
        var topMainAngles = new double[config.Longitudinal.BarCount];
        var topMainZEnds = new double[config.Longitudinal.BarCount];
        Array.Fill(topMainZEnds, double.NegativeInfinity);

        if (config.Longitudinal.SegmentationMode == LongitudinalSegmentationMode.CustomSchedule)
        {
            BuildCustomScheduleMainBars(
                pile, config, rMain, zBase, zProtrudeTop, stepDeg, dThetaSplice_deg,
                plan, spliceElevations, topMainAngles, topMainZEnds);
        }
        else
        {
            BuildAutoSplitMainBars(
                pile, config, rMain, zBase, zProtrudeTop, stepDeg, dThetaSplice_deg,
                plan, spliceElevations, topMainAngles, topMainZEnds);
        }

        BuildSpirals(config, rOuterSpiral, zBase, zProtrudeTop, spliceElevations, plan);
        BuildStiffenerRing(pile, config, rOuterSpiral, plan);
        BuildTopDowels(pile, config, rMain, rDowel, stepDeg, topMainAngles, plan);
        BuildPdaTestReinforcement(pile, config, rMain, rOuterSpiral, topMainAngles, plan);

        if (config.MarkConfigs is { Count: > 0 })
        {
            plan.MainBars.RemoveAll(b => !RebarMarkConfig.IsMarkEnabled(config.MarkConfigs, b.BarTypeName));
            plan.Spirals.RemoveAll(s => !RebarMarkConfig.IsMarkEnabled(config.MarkConfigs, s.BarTypeName));
            if (plan.StiffenerRing is not null && !RebarMarkConfig.IsMarkEnabled(config.MarkConfigs, plan.StiffenerRing.BarTypeName))
                plan.StiffenerRing = null;
            if (plan.PdaHeadStiffenerRing is not null && !RebarMarkConfig.IsMarkEnabled(config.MarkConfigs, plan.PdaHeadStiffenerRing.BarTypeName))
                plan.PdaHeadStiffenerRing = null;
            plan.TopDowels.RemoveAll(d => !RebarMarkConfig.IsMarkEnabled(config.MarkConfigs, d.BarTypeName));
            plan.HeadMeshBars.RemoveAll(h => !RebarMarkConfig.IsMarkEnabled(config.MarkConfigs, h.BarTypeName));
        }

        plan.Summary = ComputeSummary(config, rMain, rOuterSpiral, plan);
        return plan;
    }

    private static void BuildCustomScheduleMainBars(
        PileGeometryInfo pile,
        RebarConfig config,
        double rMain,
        double zBase,
        double zProtrudeTop,
        double stepDeg,
        double dThetaSplice_deg,
        CagePlan plan,
        List<double> spliceElevations,
        double[] topMainAngles,
        double[] topMainZEnds)
    {
        var longCfg = config.Longitudinal;
        var segments = longCfg.CustomSegments;
        if (segments.Count == 0)
            return;

        double prevEndEven = zBase;
        double prevEndOdd = zBase;
        double lap = longCfg.LapLength_mm;

        for (int idx = 0; idx < segments.Count; idx++)
        {
            var seg = segments[idx];
            double zStartEven = idx == 0 ? zBase : prevEndEven - lap;
            double zStartOdd = idx == 0 ? zBase : prevEndOdd - lap;

            bool extendsToTop = seg.Length_mm <= 0;
            double zEndEven = extendsToTop ? zProtrudeTop : zStartEven + seg.Length_mm;
            double zEndOdd = extendsToTop
                ? zProtrudeTop
                : (longCfg.EnableTopStagger50Percent && seg.OddBarLength_mm > 0
                    ? zStartOdd + seg.OddBarLength_mm
                    : zStartOdd + seg.Length_mm);

            int segNumber = seg.SegmentIndex > 0 ? seg.SegmentIndex : idx + 1;
            EmitSegmentBars(
                pile, longCfg, segNumber, seg.BarTypeName, seg.ApplyTangentialShift,
                rMain, stepDeg, dThetaSplice_deg,
                zStartEven, zEndEven, zStartOdd, zEndOdd,
                plan, topMainAngles, topMainZEnds);

            if (seg.PlaceSpliceSpiralAtStart && config.SpliceSpiral.Enabled)
            {
                AddUniqueElevation(spliceElevations, zStartEven);
            }

            prevEndEven = zEndEven;
            prevEndOdd = zEndOdd;
        }
    }

    private static void BuildAutoSplitMainBars(
        PileGeometryInfo pile,
        RebarConfig config,
        double rMain,
        double zBase,
        double zProtrudeTop,
        double stepDeg,
        double dThetaSplice_deg,
        CagePlan plan,
        List<double> spliceElevations,
        double[] topMainAngles,
        double[] topMainZEnds)
    {
        var longCfg = config.Longitudinal;
        double totalSpan = zProtrudeTop - zBase;
        if (totalSpan <= 0)
            return;

        double maxStock = Math.Max(1000.0, longCfg.MaxStockLength_mm);
        double lap = Math.Clamp(longCfg.LapLength_mm, 0.0, maxStock * 0.5);

        if (totalSpan <= maxStock)
        {
            double midZ = 0.5 * (zBase + zProtrudeTop);
            string barType = (midZ - zBase) <= longCfg.BottomTypeZoneHeight_mm
                ? longCfg.BottomBarTypeName
                : longCfg.TopBarTypeName;

            EmitSegmentBars(
                pile, longCfg, 1, barType, applyTangentialShift: false,
                rMain, stepDeg, dThetaSplice_deg,
                zBase, zProtrudeTop, zBase, zProtrudeTop,
                plan, topMainAngles, topMainZEnds);
            return;
        }

        double stagger = longCfg.EnableTopStagger50Percent ? lap : 0.0;
        double advancePerMaxSeg = maxStock - lap;
        int segmentCount = Math.Max(2, (int)Math.Ceiling((totalSpan - lap + stagger) / advancePerMaxSeg));

        double totalEvenLength = totalSpan + (segmentCount - 1) * lap;
        double lastEvenLength = Math.Min(maxStock - stagger, totalEvenLength / segmentCount);
        double firstSegmentsLength = (totalEvenLength - lastEvenLength) / (segmentCount - 1);

        double curStartEven = zBase;
        double curStartOdd = zBase;

        for (int idx = 0; idx < segmentCount; idx++)
        {
            bool isLast = idx == segmentCount - 1;
            bool isPenultimate = idx == segmentCount - 2;

            double lenEven = isLast ? lastEvenLength : firstSegmentsLength;
            double zEndEven = isLast ? zProtrudeTop : curStartEven + lenEven;

            double zEndOdd;
            if (isLast)
            {
                zEndOdd = zProtrudeTop;
            }
            else if (isPenultimate && stagger > 0)
            {
                zEndOdd = curStartOdd + (lenEven - stagger);
            }
            else
            {
                zEndOdd = curStartOdd + lenEven;
            }

            double midZ = 0.5 * (curStartEven + zEndEven);
            string barType = (midZ - zBase) <= longCfg.BottomTypeZoneHeight_mm
                ? longCfg.BottomBarTypeName
                : longCfg.TopBarTypeName;

            bool shift = (idx % 2) == 1;

            EmitSegmentBars(
                pile, longCfg, idx + 1, barType, shift,
                rMain, stepDeg, dThetaSplice_deg,
                curStartEven, zEndEven, curStartOdd, zEndOdd,
                plan, topMainAngles, topMainZEnds);

            if (idx > 0 && config.SpliceSpiral.Enabled)
            {
                AddUniqueElevation(spliceElevations, curStartEven);
            }

            curStartEven = zEndEven - lap;
            curStartOdd = zEndOdd - lap;
        }
    }

    private static void EmitSegmentBars(
        PileGeometryInfo pile,
        LongitudinalConfig longCfg,
        int segmentNumber,
        string barTypeName,
        bool applyTangentialShift,
        double rMain,
        double stepDeg,
        double dThetaSplice_deg,
        double zStartEven,
        double zEndEven,
        double zStartOdd,
        double zEndOdd,
        CagePlan plan,
        double[] topMainAngles,
        double[] topMainZEnds)
    {
        double shiftDeg = applyTangentialShift ? dThetaSplice_deg : 0.0;
        double stockLimit = longCfg.MaxStockLength_mm + StockLengthTolerance_mm;

        bool warnedEven = false;
        bool warnedOdd = false;

        for (int i = 0; i < longCfg.BarCount; i++)
        {
            bool isEven = (i % 2) == 0;
            double zStart = isEven ? zStartEven : zStartOdd;
            double zEnd = isEven ? zEndEven : zEndOdd;
            double angle = longCfg.StartAngle_deg + i * stepDeg + shiftDeg;
            double rad = angle * (Math.PI / 180.0);

            plan.MainBars.Add(new MainBarPlan
            {
                RingIndex = i,
                SegmentIndex = segmentNumber,
                BarTypeName = barTypeName,
                ShapeName = longCfg.ShapeName,
                Angle_deg = angle,
                Radius_mm = rMain,
                X_mm = pile.CenterX_mm + rMain * Math.Cos(rad),
                Y_mm = pile.CenterY_mm + rMain * Math.Sin(rad),
                ZStart_mm = zStart,
                ZEnd_mm = zEnd
            });

            if (zEnd >= topMainZEnds[i])
            {
                topMainZEnds[i] = zEnd;
                topMainAngles[i] = angle;
            }

            double barLen = zEnd - zStart;
            if (barLen > stockLimit)
            {
                if (isEven && !warnedEven)
                {
                    warnedEven = true;
                    plan.Warnings.Add(
                        $"Seg {segmentNumber} even bars ({barTypeName}) length {barLen:F1} mm exceeds max stock length {longCfg.MaxStockLength_mm:F0} mm.");
                }
                else if (!isEven && !warnedOdd)
                {
                    warnedOdd = true;
                    plan.Warnings.Add(
                        $"Seg {segmentNumber} odd bars ({barTypeName}) length {barLen:F1} mm exceeds max stock length {longCfg.MaxStockLength_mm:F0} mm.");
                }
            }
        }
    }

    private static void BuildSpirals(
        RebarConfig config,
        double rOuterSpiral,
        double zBase,
        double zProtrudeTop,
        List<double> spliceElevations,
        CagePlan plan)
    {
        double curTop = zProtrudeTop;
        foreach (var zone in config.SpiralZonesFromTop)
        {
            double zStart;
            double height;
            if (zone.Height_mm > 0)
            {
                zStart = curTop - zone.Height_mm;
                height = zone.Height_mm;
            }
            else
            {
                zStart = zBase - BottomSpiralExtension_mm;
                height = curTop - zStart;
            }

            if (height > 0)
            {
                plan.Spirals.Add(new SpiralPlan
                {
                    Role = "MainSpiral",
                    BarTypeName = zone.BarTypeName,
                    ShapeName = config.SpiralShapeName,
                    OuterRadius_mm = rOuterSpiral,
                    ZStart_mm = zStart,
                    Height_mm = height,
                    Pitch_mm = zone.Pitch_mm,
                    BaseFinishingTurns = zone.BaseFinishingTurns,
                    TopFinishingTurns = zone.TopFinishingTurns
                });
            }

            curTop = zStart;
        }

        if (config.SpliceSpiral.Enabled)
        {
            foreach (double spliceZ in spliceElevations)
            {
                plan.Spirals.Add(new SpiralPlan
                {
                    Role = "SpliceSpiral",
                    BarTypeName = config.SpliceSpiral.BarTypeName,
                    ShapeName = config.SpliceSpiral.ShapeName,
                    OuterRadius_mm = rOuterSpiral,
                    ZStart_mm = spliceZ,
                    Height_mm = config.SpliceSpiral.Height_mm,
                    Pitch_mm = config.SpliceSpiral.Pitch_mm
                });
            }
        }
    }

    private static void BuildStiffenerRing(
        PileGeometryInfo pile,
        RebarConfig config,
        double rOuterSpiral,
        CagePlan plan)
    {
        if (!config.StiffenerRing.Enabled)
            return;

        double zStart = pile.ZBot_mm + config.StiffenerRing.BottomOffsetFromPileBottom_mm;
        double zEnd = config.PdaTest.Enabled
            ? pile.ZTop_mm + config.PdaTest.MainStiffenerTopExtensionAbovePileTop_mm
            : pile.ZTop_mm - config.StiffenerRing.TopOffsetBelowPileTop_mm;
        double distLen = Math.Max(0.0, zEnd - zStart);
        double spacing = config.StiffenerRing.Spacing_mm;
        double barDia = Math.Max(0.0, config.StiffenerRing.BarDiameter_mm);
        int qty = spacing > 0
            ? Math.Max(1, (int)Math.Floor((distLen + spacing) / (spacing + barDia)))
            : 1;

        plan.StiffenerRing = new StiffenerRingPlan
        {
            BarTypeName = config.StiffenerRing.BarTypeName,
            ShapeName = config.StiffenerRing.ShapeName,
            OuterRadius_mm = rOuterSpiral,
            OverlapArcLengthA_mm = config.StiffenerRing.OverlapArcLengthA_mm,
            ZStart_mm = zStart,
            DistributionLength_mm = distLen,
            Spacing_mm = spacing,
            EstimatedQuantity = qty
        };
    }

    private static void BuildTopDowels(
        PileGeometryInfo pile,
        RebarConfig config,
        double rMain,
        double rDowel,
        double stepDeg,
        double[] topMainAngles,
        CagePlan plan)
    {
        if (!config.TopDowel.Enabled)
            return;

        var dowelCfg = config.TopDowel;
        double dThetaDowel_deg = dowelCfg.PlacementMode == TopDowelPlacementMode.AdjacentToMainBar
            ? ((config.Longitudinal.BarDiameter_mm * 0.5 + dowelCfg.BarDiameter_mm * 0.5 + dowelCfg.ExtraClearance_mm) / rDowel) * (180.0 / Math.PI)
            : stepDeg * 0.5;

        double zStart = pile.ZTop_mm + dowelCfg.StartOffsetFromPileTop_mm;
        double zEnd = zStart + dowelCfg.HeightAbovePileTop_mm;

        for (int i = 0; i < config.Longitudinal.BarCount; i++)
        {
            double mainAngle = topMainAngles[i];
            double mainRad = mainAngle * (Math.PI / 180.0);
            double mainX = pile.CenterX_mm + rMain * Math.Cos(mainRad);
            double mainY = pile.CenterY_mm + rMain * Math.Sin(mainRad);

            double dowelAngle = mainAngle + dThetaDowel_deg;
            double dowelRad = dowelAngle * (Math.PI / 180.0);
            double dowelX = pile.CenterX_mm + rDowel * Math.Cos(dowelRad);
            double dowelY = pile.CenterY_mm + rDowel * Math.Sin(dowelRad);

            double dx = dowelX - mainX;
            double dy = dowelY - mainY;
            double dist = Math.Sqrt(dx * dx + dy * dy);

            plan.TopDowels.Add(new TopDowelPlan
            {
                RingIndex = i,
                BarTypeName = dowelCfg.BarTypeName,
                ShapeName = dowelCfg.ShapeName,
                EndHookTypeName = dowelCfg.EndHookTypeName,
                HookPointsInward = dowelCfg.HookPointsInward,
                Angle_deg = dowelAngle,
                Radius_mm = rDowel,
                X_mm = dowelX,
                Y_mm = dowelY,
                ZStart_mm = zStart,
                ZEnd_mm = zEnd,
                DistanceToNearestMainBar_mm = dist
            });
        }
    }

    private static void BuildPdaTestReinforcement(
        PileGeometryInfo pile,
        RebarConfig config,
        double rMain,
        double rOuterSpiral,
        double[] topMainAngles,
        CagePlan plan)
    {
        PdaTestConfig pda = config.PdaTest;
        if (!pda.Enabled)
            return;

        // 1. Extra top longitudinal bars (B1b): placed right next to B5 (B1 -> B5 -> B1b contact)
        if (pda.EnableExtraMainBars && pda.ExtraMainBarLength_mm > 0)
        {
            double zEnd = pile.ZTop_mm + pda.ExtraMainBarTopAbovePileTop_mm;
            double zStart = zEnd - pda.ExtraMainBarLength_mm;

            double arcOffset_mm = (config.TopDowel.Enabled && config.TopDowel.PlacementMode == TopDowelPlacementMode.AdjacentToMainBar)
                ? (config.Longitudinal.BarDiameter_mm * 0.5 + config.TopDowel.BarDiameter_mm + pda.ExtraMainBarDiameter_mm * 0.5 + config.TopDowel.ExtraClearance_mm)
                : (config.Longitudinal.BarDiameter_mm * 0.5 + pda.ExtraMainBarDiameter_mm * 0.5);
            double dThetaB1b_deg = (arcOffset_mm / rMain) * (180.0 / Math.PI);

            for (int i = 0; i < config.Longitudinal.BarCount; i++)
            {
                double ang = topMainAngles[i] + dThetaB1b_deg;
                double rad = ang * (Math.PI / 180.0);
                plan.MainBars.Add(new MainBarPlan
                {
                    RingIndex = i,
                    SegmentIndex = 99,
                    BarTypeName = pda.ExtraMainBarTypeName,
                    ShapeName = pda.ExtraMainBarShapeName,
                    Angle_deg = ang,
                    Radius_mm = rMain,
                    X_mm = pile.CenterX_mm + rMain * Math.Cos(rad),
                    Y_mm = pile.CenterY_mm + rMain * Math.Sin(rad),
                    ZStart_mm = zStart,
                    ZEnd_mm = zEnd
                });
            }
        }

        // 2. Extra head spiral (B2c)
        if (pda.EnableHeadSpiral && pda.HeadSpiralHeight_mm > 0 && pda.HeadSpiralPitch_mm > 0)
        {
            double zEnd = pile.ZTop_mm + pda.HeadSpiralTopAbovePileTop_mm;
            double zStart = zEnd - pda.HeadSpiralHeight_mm;
            plan.Spirals.Add(new SpiralPlan
            {
                Role = "PdaHeadSpiral",
                BarTypeName = pda.HeadSpiralBarTypeName,
                ShapeName = pda.HeadSpiralShapeName,
                OuterRadius_mm = rOuterSpiral,
                ZStart_mm = zStart,
                Height_mm = pda.HeadSpiralHeight_mm,
                Pitch_mm = pda.HeadSpiralPitch_mm,
                BaseFinishingTurns = 0,
                TopFinishingTurns = 0
            });
        }

        // 3. Tight head stiffener rings (B3, 3 rings @ 50 mm, NumberWithSpacing)
        if (pda.EnableHeadStiffenerRings && pda.HeadStiffenerCount > 0)
        {
            double distLen = Math.Max(0.0, (pda.HeadStiffenerCount - 1) * pda.HeadStiffenerSpacing_mm);
            double zEnd = pile.ZTop_mm + pda.HeadStiffenerTopAbovePileTop_mm;
            double zStart = zEnd - distLen;
            plan.PdaHeadStiffenerRing = new StiffenerRingPlan
            {
                Role = "PdaHeadStiffener",
                BarTypeName = pda.HeadStiffenerBarTypeName,
                ShapeName = pda.HeadStiffenerShapeName,
                OuterRadius_mm = rOuterSpiral,
                OverlapArcLengthA_mm = config.StiffenerRing.OverlapArcLengthA_mm,
                ZStart_mm = zStart,
                DistributionLength_mm = distLen,
                Spacing_mm = pda.HeadStiffenerSpacing_mm,
                EstimatedQuantity = pda.HeadStiffenerCount,
                UseNumberWithSpacing = true
            };
        }

        // 4. 2-way top impact head mesh (B6, M_02 with 90 deg hooks down)
        if (pda.EnableHeadMesh && pda.HeadMeshSpacing_mm > 0 && pda.HeadMeshArraySpan_mm >= 0)
        {
            int countPerDir = Math.Max(1, (int)Math.Floor(pda.HeadMeshArraySpan_mm / pda.HeadMeshSpacing_mm) + 1);
            double halfSpan = (countPerDir - 1) * pda.HeadMeshSpacing_mm * 0.5;
            double rMesh = Math.Max(50.0, rOuterSpiral);
            double zLayer0 = pile.ZTop_mm + pda.HeadMeshTopAbovePileTop_mm;
            double zLayer1 = zLayer0 - pda.HeadMeshLayerStep_mm;

            for (int i = 0; i < countPerDir; i++)
            {
                double offset = -halfSpan + i * pda.HeadMeshSpacing_mm;
                if (Math.Abs(offset) >= rMesh - 25.0)
                    continue;

                double halfChord = Math.Sqrt(rMesh * rMesh - offset * offset);

                // Layer 0: along X (-X -> +X), Normal = (0, -1) -> Right hooks bend down (-Z)
                plan.HeadMeshBars.Add(new HeadMeshBarPlan
                {
                    LayerIndex = 0,
                    BarIndex = i,
                    BarTypeName = pda.HeadMeshBarTypeName,
                    ShapeName = pda.HeadMeshShapeName,
                    HookTypeName = pda.HeadMeshHookTypeName,
                    StartX_mm = pile.CenterX_mm - halfChord,
                    StartY_mm = pile.CenterY_mm + offset,
                    EndX_mm = pile.CenterX_mm + halfChord,
                    EndY_mm = pile.CenterY_mm + offset,
                    Z_mm = zLayer0,
                    NormalX = 0.0,
                    NormalY = -1.0
                });

                // Layer 1: along Y (+Y -> -Y), Normal = (-1, 0) -> Right hooks bend down (-Z)
                plan.HeadMeshBars.Add(new HeadMeshBarPlan
                {
                    LayerIndex = 1,
                    BarIndex = i,
                    BarTypeName = pda.HeadMeshBarTypeName,
                    ShapeName = pda.HeadMeshShapeName,
                    HookTypeName = pda.HeadMeshHookTypeName,
                    StartX_mm = pile.CenterX_mm + offset,
                    StartY_mm = pile.CenterY_mm + halfChord,
                    EndX_mm = pile.CenterX_mm + offset,
                    EndY_mm = pile.CenterY_mm - halfChord,
                    Z_mm = zLayer1,
                    NormalX = -1.0,
                    NormalY = 0.0
                });
            }
        }
    }

    private static CageSummary ComputeSummary(
        RebarConfig config,
        double rMain,
        double rOuterSpiral,
        CagePlan plan)
    {
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        double totalMassKg = 0.0;

        foreach (var bar in plan.MainBars)
        {
            IncrementCount(counts, bar.BarTypeName);
            double d = bar.SegmentIndex == 99 ? config.PdaTest.ExtraMainBarDiameter_mm : config.Longitudinal.BarDiameter_mm;
            totalMassKg += BarMassKg(d, bar.Length_mm);
        }

        var zoneDiaByType = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var z in config.SpiralZonesFromTop)
        {
            zoneDiaByType[z.BarTypeName] = z.BarDiameter_mm;
        }

        foreach (var sp in plan.Spirals)
        {
            IncrementCount(counts, sp.BarTypeName);
            double d = sp.Role == "SpliceSpiral"
                ? config.SpliceSpiral.BarDiameter_mm
                : sp.Role == "PdaHeadSpiral"
                    ? config.PdaTest.HeadSpiralBarDiameter_mm
                    : (zoneDiaByType.TryGetValue(sp.BarTypeName, out double zd) ? zd : 15.9);

            double meanR = Math.Max(1.0, sp.OuterRadius_mm - d * 0.5);
            double pitch = Math.Max(1.0, sp.Pitch_mm);
            double turns = sp.Height_mm / pitch + sp.BaseFinishingTurns + sp.TopFinishingTurns;
            double turnLen = Math.Sqrt(Math.Pow(2.0 * Math.PI * meanR, 2) + pitch * pitch);
            totalMassKg += BarMassKg(d, turns * turnLen);
        }

        if (plan.StiffenerRing != null)
        {
            IncrementCount(counts, plan.StiffenerRing.BarTypeName);
            double d = config.StiffenerRing.BarDiameter_mm;
            double meanR = Math.Max(1.0, plan.StiffenerRing.OuterRadius_mm - d * 0.5);
            double singleLen = 2.0 * Math.PI * meanR + plan.StiffenerRing.OverlapArcLengthA_mm;
            totalMassKg += BarMassKg(d, singleLen * plan.StiffenerRing.EstimatedQuantity);
        }

        if (plan.PdaHeadStiffenerRing != null)
        {
            IncrementCount(counts, plan.PdaHeadStiffenerRing.BarTypeName);
            double d = config.StiffenerRing.BarDiameter_mm;
            double meanR = Math.Max(1.0, plan.PdaHeadStiffenerRing.OuterRadius_mm - d * 0.5);
            double singleLen = 2.0 * Math.PI * meanR + plan.PdaHeadStiffenerRing.OverlapArcLengthA_mm;
            totalMassKg += BarMassKg(d, singleLen * plan.PdaHeadStiffenerRing.EstimatedQuantity);
        }

        foreach (var dowel in plan.TopDowels)
        {
            IncrementCount(counts, dowel.BarTypeName);
            totalMassKg += BarMassKg(config.TopDowel.BarDiameter_mm, dowel.ZEnd_mm - dowel.ZStart_mm);
        }

        foreach (var meshBar in plan.HeadMeshBars)
        {
            IncrementCount(counts, meshBar.BarTypeName);
            // Approximate total bar length including 2x standard 90-deg hooks (~300 mm each)
            totalMassKg += BarMassKg(config.PdaTest.HeadMeshBarDiameter_mm, meshBar.ChordLength_mm + 600.0);
        }

        int stiffenerSets = (plan.StiffenerRing != null ? 1 : 0) + (plan.PdaHeadStiffenerRing != null ? 1 : 0);
        int stiffenerBars = (plan.StiffenerRing?.EstimatedQuantity ?? 0) + (plan.PdaHeadStiffenerRing?.EstimatedQuantity ?? 0);

        return new CageSummary
        {
            TotalRebarSets = plan.MainBars.Count + plan.Spirals.Count + stiffenerSets + plan.TopDowels.Count + plan.HeadMeshBars.Count,
            TotalBarCount = plan.MainBars.Count + plan.Spirals.Count + stiffenerBars + plan.TopDowels.Count + plan.HeadMeshBars.Count,
            MainBarRadius_mm = rMain,
            SpiralOuterRadius_mm = rOuterSpiral,
            EstimatedTotalSteelMass_kg = totalMassKg,
            SetCountsByType = counts
        };
    }

    private static double BarMassKg(double diameter_mm, double length_mm)
    {
        double d_m = diameter_mm * 0.001;
        double l_m = Math.Max(0.0, length_mm) * 0.001;
        return Math.PI * d_m * d_m * 0.25 * l_m * SteelDensityKgPerM3;
    }

    private static void IncrementCount(Dictionary<string, int> counts, string key)
    {
        counts.TryGetValue(key, out int cur);
        counts[key] = cur + 1;
    }

    private static void AddUniqueElevation(List<double> elevations, double z)
    {
        const double tolerance = 0.1;
        foreach (double existing in elevations)
        {
            if (Math.Abs(existing - z) < tolerance)
                return;
        }
        elevations.Add(z);
    }
}
