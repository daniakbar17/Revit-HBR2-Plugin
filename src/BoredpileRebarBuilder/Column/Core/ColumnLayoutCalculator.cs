using BoredpileRebarBuilder.Column.Models;
using BoredpileRebarBuilder.Models;

namespace BoredpileRebarBuilder.Column.Core;

/// <summary>
/// Pure C# geometric layout calculator for column/pier rebar.
/// All linear dimensions are in millimetres and angles are in degrees.
/// </summary>
public static class ColumnLayoutCalculator
{
    private const double Arc45Factor = 0.7071067811865475244;

    /// <summary>
    /// Computes the complete rebar layout plan for a column/pier host.
    /// </summary>
    public static ColumnPlan Calculate(ColumnGeometryInfo host, ColumnRebarConfig config)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(config);

        if (host.WidthX_mm <= 0)
            throw new ArgumentOutOfRangeException(nameof(host), "Column WidthX_mm must be positive.");
        if (host.LengthY_mm <= 0)
            throw new ArgumentOutOfRangeException(nameof(host), "Column LengthY_mm must be positive.");
        if (host.HeightZ_mm <= 0)
            throw new ArgumentOutOfRangeException(nameof(host), "Column HeightZ_mm must be positive.");

        double cSide = config.UseHostCovers && host.CoverSide_mm > 0 ? host.CoverSide_mm : config.CoverSide_mm;
        if (host.WidthX_mm <= 2.0 * cSide)
            throw new InvalidOperationException("Column width is too small for side covers.");
        if (host.LengthY_mm <= 2.0 * cSide)
            throw new InvalidOperationException("Column length is too small for side covers.");

        double dMain = config.Longitudinal.BarDiameter_mm;
        double dTie = config.Transverse.BarDiameter_mm;

        double w = host.WidthX_mm;
        double l = host.LengthY_mm;

        double xHoop = w * 0.5 - cSide - dTie * 0.5;
        double yHoop = l * 0.5 - cSide - dTie * 0.5;
        double rHoop = host.CornerRadius_mm > 1.0 ? Math.Max(42.0, host.CornerRadius_mm - cSide) : 0.0;
        double xTan = xHoop - rHoop;
        double yTan = yHoop - rHoop;

        double xMain = w * 0.5 - cSide - dTie - dMain * 0.5;
        double yMain = l * 0.5 - cSide - dTie - dMain * 0.5;

        if (xTan <= 0 || yTan <= 0 || xMain <= 0 || yMain <= 0)
            throw new InvalidOperationException("Effective column core dimensions must be positive.");

        var plan = new ColumnPlan
        {
            Host = host,
            EffectiveCoverSide_mm = cSide,
            EffectiveHoopCornerRadius_mm = rHoop
        };

        double zMainTop = ResolveMainTopZ(host, config.Longitudinal);

        BuildLongitudinalBars(host, config.Longitudinal, dMain, xMain, yMain, xTan, yTan, zMainTop, plan);
        BuildTransverseZones(config.Transverse, w, cSide, dTie, xHoop, yHoop, rHoop, xTan, yTan, zMainTop, plan);

        if (config.MarkConfigs is { Count: > 0 })
        {
            plan.BarSets.RemoveAll(s => !RebarMarkConfig.IsMarkEnabled(config.MarkConfigs, s.BarTypeName));
        }

        FinalizeSummary(plan);
        return plan;
    }

    private static double ResolveMainTopZ(ColumnGeometryInfo host, ColumnLongitudinalConfig cfg)
    {
        double topProtrusion = cfg.UseDetectedPierheadForTop && host.HasPierheadAbove
            ? Math.Max(0.0, host.DetectedPierheadHeight_mm - cfg.PierheadTopClearance_mm)
            : cfg.TopProtrusionAboveColumn_mm;
        return host.HeightZ_mm + topProtrusion;
    }

    private static void BuildLongitudinalBars(
        ColumnGeometryInfo host,
        ColumnLongitudinalConfig cfg,
        double dMain,
        double xMain,
        double yMain,
        double xTan,
        double yTan,
        double zMainTop,
        ColumnPlan plan)
    {
        if (!cfg.Enabled)
            return;

        if (cfg.LongFaceSpacing_mm <= 0)
            throw new ArgumentOutOfRangeException(nameof(cfg), "LongFaceSpacing_mm must be positive.");
        if (cfg.ShortFaceSpacing_mm <= 0)
            throw new ArgumentOutOfRangeException(nameof(cfg), "ShortFaceSpacing_mm must be positive.");

        double zBotLong = -(cfg.UseDetectedPilecapForEmbedment && host.HasPilecapBelow
            ? Math.Max(0.0, host.DetectedPilecapDepth_mm - cfg.PilecapBottomClearance_mm)
            : cfg.BottomEmbedmentLong_mm);

        double zBotShort = -(cfg.UseDetectedPilecapForEmbedment && host.HasPilecapBelow
            ? Math.Max(0.0, host.DetectedPilecapDepth_mm - cfg.PilecapBottomClearance_mm)
            : cfg.BottomEmbedmentShort_mm);

        // Long faces ±X (P2a)
        double arrLenY = 2.0 * yTan - dMain;
        if (arrLenY <= 0)
        {
            plan.Warnings.Add("Skipped MainLong (±X): non-positive array length.");
        }
        else
        {
            int countLong = ComputeMaxSpacingCount(arrLenY, cfg.LongFaceSpacing_mm);
            var normalLong = new ColumnVector3D(0.0, -1.0, 0.0);

            BuildFaceTiers(
                groupName: "MainLong",
                faceTag: "PosX",
                tier1Type: cfg.LongFaceBarTypeName,
                tier2Type: cfg.LongFaceBarTypeName,
                tier3Type: cfg.LongFaceBarTypeName,
                cfg: cfg,
                dMain: dMain,
                spacing_mm: cfg.LongFaceSpacing_mm,
                arrayLength_mm: arrLenY,
                barCount: countLong,
                normal: normalLong,
                footStart: new ColumnPoint3D(xMain + cfg.BottomFootOuterLength_mm - dMain * 0.5, yTan, zBotLong),
                cornerBot: new ColumnPoint3D(xMain, yTan, zBotLong),
                baseX: xMain,
                baseY: yTan,
                shiftX: 0.0,
                shiftY: -cfg.ContactSpliceShift_mm,
                zMainTop: zMainTop,
                plan: plan);

            BuildFaceTiers(
                groupName: "MainLong",
                faceTag: "NegX",
                tier1Type: cfg.LongFaceBarTypeName,
                tier2Type: cfg.LongFaceBarTypeName,
                tier3Type: cfg.LongFaceBarTypeName,
                cfg: cfg,
                dMain: dMain,
                spacing_mm: cfg.LongFaceSpacing_mm,
                arrayLength_mm: arrLenY,
                barCount: countLong,
                normal: normalLong,
                footStart: new ColumnPoint3D(-xMain - cfg.BottomFootOuterLength_mm + dMain * 0.5, yTan, zBotLong),
                cornerBot: new ColumnPoint3D(-xMain, yTan, zBotLong),
                baseX: -xMain,
                baseY: yTan,
                shiftX: 0.0,
                shiftY: -cfg.ContactSpliceShift_mm,
                zMainTop: zMainTop,
                plan: plan);
        }

        // Short faces ±Y (P1a/P1a-1/P1a-2 & P1b/P1b-1/P1b-2)
        double arrLenX = 2.0 * xTan - dMain;
        if (arrLenX <= 0)
        {
            plan.Warnings.Add("Skipped MainShort (±Y): non-positive array length.");
        }
        else
        {
            int countShort = ComputeMaxSpacingCount(arrLenX, cfg.ShortFaceSpacing_mm);

            BuildFaceTiers(
                groupName: "MainShort",
                faceTag: "PosY",
                tier1Type: cfg.ShortFacePosYBarTypes.Tier1,
                tier2Type: cfg.ShortFacePosYBarTypes.Tier2,
                tier3Type: cfg.ShortFacePosYBarTypes.Tier3,
                cfg: cfg,
                dMain: dMain,
                spacing_mm: cfg.ShortFaceSpacing_mm,
                arrayLength_mm: arrLenX,
                barCount: countShort,
                normal: new ColumnVector3D(-1.0, 0.0, 0.0),
                footStart: new ColumnPoint3D(xTan, yMain + cfg.BottomFootOuterLength_mm - dMain * 0.5, zBotShort),
                cornerBot: new ColumnPoint3D(xTan, yMain, zBotShort),
                baseX: xTan,
                baseY: yMain,
                shiftX: -cfg.ContactSpliceShift_mm,
                shiftY: 0.0,
                zMainTop: zMainTop,
                plan: plan);

            BuildFaceTiers(
                groupName: "MainShort",
                faceTag: "NegY",
                tier1Type: cfg.ShortFaceNegYBarTypes.Tier1,
                tier2Type: cfg.ShortFaceNegYBarTypes.Tier2,
                tier3Type: cfg.ShortFaceNegYBarTypes.Tier3,
                cfg: cfg,
                dMain: dMain,
                spacing_mm: cfg.ShortFaceSpacing_mm,
                arrayLength_mm: arrLenX,
                barCount: countShort,
                normal: new ColumnVector3D(1.0, 0.0, 0.0),
                footStart: new ColumnPoint3D(-xTan, -yMain - cfg.BottomFootOuterLength_mm + dMain * 0.5, zBotShort),
                cornerBot: new ColumnPoint3D(-xTan, -yMain, zBotShort),
                baseX: -xTan,
                baseY: -yMain,
                shiftX: cfg.ContactSpliceShift_mm,
                shiftY: 0.0,
                zMainTop: zMainTop,
                plan: plan);
        }
    }

    private static void BuildFaceTiers(
        string groupName,
        string faceTag,
        string tier1Type,
        string tier2Type,
        string tier3Type,
        ColumnLongitudinalConfig cfg,
        double dMain,
        double spacing_mm,
        double arrayLength_mm,
        int barCount,
        ColumnVector3D normal,
        ColumnPoint3D footStart,
        ColumnPoint3D cornerBot,
        double baseX,
        double baseY,
        double shiftX,
        double shiftY,
        double zMainTop,
        ColumnPlan plan)
    {
        double zStarterTop = Math.Min(zMainTop, cfg.StarterTopZ_mm);

        // Tier 1: Starter L-bar (M_17A)
        plan.BarSets.Add(new ColumnBarSetPlan
        {
            Role = $"{groupName}-{faceTag}-Tier1",
            GroupName = groupName,
            BarTypeName = tier1Type,
            ShapeName = cfg.StarterShapeName,
            BarDiameter_mm = dMain,
            Segments = new List<ColumnCurveSegment>
            {
                Line(footStart, cornerBot),
                Line(cornerBot, new ColumnPoint3D(baseX, baseY, zStarterTop))
            },
            Normal = normal,
            LayoutRule = ColumnLayoutRule.MaximumSpacing,
            ArrayLength_mm = arrayLength_mm,
            Spacing_mm = spacing_mm,
            BarsOnNormalSide = true,
            IncludeFirstBar = true,
            IncludeLastBar = true,
            BarCount = barCount
        });

        if (zMainTop <= cfg.StarterTopZ_mm)
            return;

        // Tier 2: Straight bar shifted by 1*d_b along face tangent
        double zTier2Top = Math.Min(zMainTop, cfg.MidTierLength_mm);
        double x2 = baseX + shiftX;
        double y2 = baseY + shiftY;

        plan.BarSets.Add(new ColumnBarSetPlan
        {
            Role = $"{groupName}-{faceTag}-Tier2",
            GroupName = groupName,
            BarTypeName = tier2Type,
            ShapeName = cfg.StraightShapeName,
            BarDiameter_mm = dMain,
            Segments = new List<ColumnCurveSegment>
            {
                Line(new ColumnPoint3D(x2, y2, 0.0), new ColumnPoint3D(x2, y2, zTier2Top))
            },
            Normal = normal,
            LayoutRule = ColumnLayoutRule.MaximumSpacing,
            ArrayLength_mm = arrayLength_mm,
            Spacing_mm = spacing_mm,
            BarsOnNormalSide = true,
            IncludeFirstBar = true,
            IncludeLastBar = true,
            BarCount = barCount
        });

        if (zMainTop <= cfg.MidTierLength_mm)
            return;

        // Tier 3 (and extra tiers if column exceeds MaxStockLength_mm)
        double maxStock = cfg.MaxStockLength_mm > cfg.LapLength_mm
            ? cfg.MaxStockLength_mm
            : 12050.0;

        double zTierStart = cfg.MidTierLength_mm - cfg.LapLength_mm;
        int tierIdx = 3;
        while (zTierStart < zMainTop - 1e-3)
        {
            bool isShifted = (tierIdx % 2) == 0;
            double xt = isShifted ? x2 : baseX;
            double yt = isShifted ? y2 : baseY;
            double zTierEnd = Math.Min(zMainTop, zTierStart + maxStock);

            string role = tierIdx == 3
                ? $"{groupName}-{faceTag}-Tier3"
                : $"{groupName}-{faceTag}-Tier{tierIdx}";

            plan.BarSets.Add(new ColumnBarSetPlan
            {
                Role = role,
                GroupName = groupName,
                BarTypeName = tier3Type,
                ShapeName = cfg.StraightShapeName,
                BarDiameter_mm = dMain,
                Segments = new List<ColumnCurveSegment>
                {
                    Line(new ColumnPoint3D(xt, yt, zTierStart), new ColumnPoint3D(xt, yt, zTierEnd))
                },
                Normal = normal,
                LayoutRule = ColumnLayoutRule.MaximumSpacing,
                ArrayLength_mm = arrayLength_mm,
                Spacing_mm = spacing_mm,
                BarsOnNormalSide = true,
                IncludeFirstBar = true,
                IncludeLastBar = true,
                BarCount = barCount
            });

            if (zTierEnd >= zMainTop - 1e-3)
                break;

            zTierStart = zTierEnd - cfg.LapLength_mm;
            tierIdx++;
        }
    }

    private static void BuildTransverseZones(
        ColumnTransverseConfig cfg,
        double w,
        double cSide,
        double dTie,
        double xHoop,
        double yHoop,
        double rHoop,
        double xTan,
        double yTan,
        double zMainTop,
        ColumnPlan plan)
    {
        BuildTransverseZone(
            zonePrefix: "Bottom",
            zoneCfg: cfg.BottomZone,
            zStart: cfg.BottomZoneStartZ_mm,
            zEnd: cfg.BottomZoneTopZ_mm,
            crossTieXAtStartZ: true,
            w: w,
            cSide: cSide,
            dTie: dTie,
            xHoop: xHoop,
            yHoop: yHoop,
            rHoop: rHoop,
            xTan: xTan,
            yTan: yTan,
            plan: plan);

        double zUpperEnd = zMainTop + cfg.UpperZoneTopZOffsetFromMainTop_mm;
        BuildTransverseZone(
            zonePrefix: "Upper",
            zoneCfg: cfg.UpperZone,
            zStart: cfg.UpperZoneStartZ_mm,
            zEnd: zUpperEnd,
            crossTieXAtStartZ: false,
            w: w,
            cSide: cSide,
            dTie: dTie,
            xHoop: xHoop,
            yHoop: yHoop,
            rHoop: rHoop,
            xTan: xTan,
            yTan: yTan,
            plan: plan);
    }

    private static void BuildTransverseZone(
        string zonePrefix,
        TransverseZoneConfig zoneCfg,
        double zStart,
        double zEnd,
        bool crossTieXAtStartZ,
        double w,
        double cSide,
        double dTie,
        double xHoop,
        double yHoop,
        double rHoop,
        double xTan,
        double yTan,
        ColumnPlan plan)
    {
        if (!zoneCfg.Enabled)
            return;

        if (zoneCfg.Spacing_mm <= 0)
            throw new ArgumentOutOfRangeException(nameof(zoneCfg), $"{zonePrefix}Zone spacing must be positive.");

        double arrLenZ = zEnd - zStart;
        if (arrLenZ <= 0)
        {
            plan.Warnings.Add($"Skipped {zonePrefix}Zone: non-positive vertical span ({arrLenZ:F1} mm).");
            return;
        }

        int barCount = ComputeMaxSpacingCount(arrLenZ, zoneCfg.Spacing_mm);
        var normalZ = new ColumnVector3D(0.0, 0.0, 1.0);

        if (zoneCfg.HoopEnabled)
        {
            double legOuter = Math.Min(w - 2.0 * cSide, Math.Max(zoneCfg.HoopLegOuterLength_mm, w * 0.55));
            double xEndLeft = -w * 0.5 + cSide + legOuter;
            double xEndRight = w * 0.5 - cSide - legOuter;
            double zLeft = zStart;
            double zRight = zStart - dTie;

            string hoopGroup = $"{zonePrefix}Hoop";

            plan.BarSets.Add(new ColumnBarSetPlan
            {
                Role = $"{hoopGroup}-Left",
                GroupName = hoopGroup,
                BarTypeName = zoneCfg.HoopBarTypeName,
                ShapeName = zoneCfg.HoopShapeName,
                UseCreateFromCurvesAsStirrupTie = true,
                BarDiameter_mm = dTie,
                Segments = BuildLeftUHoopSegments(xEndLeft, xHoop, yHoop, rHoop, xTan, yTan, zLeft),
                Normal = normalZ,
                LayoutRule = ColumnLayoutRule.MaximumSpacing,
                ArrayLength_mm = arrLenZ,
                Spacing_mm = zoneCfg.Spacing_mm,
                BarsOnNormalSide = true,
                IncludeFirstBar = true,
                IncludeLastBar = true,
                StartHookTypeName = zoneCfg.HoopHookTypeName,
                EndHookTypeName = zoneCfg.HoopHookTypeName,
                StartHookOrientation = ColumnHookOrientation.Right,
                EndHookOrientation = ColumnHookOrientation.Right,
                BarCount = barCount
            });

            plan.BarSets.Add(new ColumnBarSetPlan
            {
                Role = $"{hoopGroup}-Right",
                GroupName = hoopGroup,
                BarTypeName = zoneCfg.HoopBarTypeName,
                ShapeName = zoneCfg.HoopShapeName,
                UseCreateFromCurvesAsStirrupTie = true,
                BarDiameter_mm = dTie,
                Segments = BuildRightUHoopSegments(xEndRight, xHoop, yHoop, rHoop, xTan, yTan, zRight),
                Normal = normalZ,
                LayoutRule = ColumnLayoutRule.MaximumSpacing,
                ArrayLength_mm = arrLenZ,
                Spacing_mm = zoneCfg.Spacing_mm,
                BarsOnNormalSide = true,
                IncludeFirstBar = true,
                IncludeLastBar = true,
                StartHookTypeName = zoneCfg.HoopHookTypeName,
                EndHookTypeName = zoneCfg.HoopHookTypeName,
                StartHookOrientation = ColumnHookOrientation.Right,
                EndHookOrientation = ColumnHookOrientation.Right,
                BarCount = barCount
            });
        }

        if (zoneCfg.CrossTieYEnabled && zoneCfg.CrossTieYCount > 0)
        {
            double xMin = -xTan + 40.0;
            double xMax = xTan - 40.0;
            if (xMax < xMin)
            {
                plan.Warnings.Add($"Skipped {zonePrefix}CrossTieY: invalid X span.");
            }
            else
            {
                double zTieY = zStart - 2.0 * dTie;
                string groupY = $"{zonePrefix}CrossTieY";
                int n = zoneCfg.CrossTieYCount;

                for (int i = 0; i < n; i++)
                {
                    double x = n == 1 ? 0.0 : xMin + (xMax - xMin) * i / (n - 1);
                    bool even = (i % 2) == 0;
                    var p0 = new ColumnPoint3D(x, even ? yHoop : -yHoop, zTieY);
                    var p1 = new ColumnPoint3D(x, even ? -yHoop : yHoop, zTieY);

                    plan.BarSets.Add(new ColumnBarSetPlan
                    {
                        Role = $"{groupY}-{i + 1}",
                        GroupName = groupY,
                        BarTypeName = zoneCfg.CrossTieYBarTypeName,
                        ShapeName = zoneCfg.CrossTieYShapeName,
                        UseCreateFromCurvesAsStirrupTie = true,
                        BarDiameter_mm = dTie,
                        Segments = new List<ColumnCurveSegment> { Line(p0, p1) },
                        Normal = normalZ,
                        LayoutRule = ColumnLayoutRule.MaximumSpacing,
                        ArrayLength_mm = arrLenZ,
                        Spacing_mm = zoneCfg.Spacing_mm,
                        BarsOnNormalSide = true,
                        IncludeFirstBar = true,
                        IncludeLastBar = true,
                        StartHookTypeName = zoneCfg.CrossTieStartHookTypeName,
                        EndHookTypeName = zoneCfg.CrossTieEndHookTypeName,
                        StartHookOrientation = ColumnHookOrientation.Right,
                        EndHookOrientation = ColumnHookOrientation.Right,
                        OverrideHookLengths = zoneCfg.OverrideCrossTieHookLengths,
                        StartHookLength_mm = zoneCfg.CrossTieStartHookLength_mm,
                        EndHookLength_mm = zoneCfg.CrossTieEndHookLength_mm,
                        BarCount = barCount
                    });
                }
            }
        }

        if (zoneCfg.CrossTieXEnabled && zoneCfg.CrossTieXCount > 0)
        {
            double yMin = -yTan + 165.0;
            double yMax = yTan - 165.0;
            if (yMax < yMin)
            {
                plan.Warnings.Add($"Skipped {zonePrefix}CrossTieX: invalid Y span.");
            }
            else
            {
                double zTieX = crossTieXAtStartZ ? zStart : zStart - 3.0 * dTie;
                string groupX = $"{zonePrefix}CrossTieX";
                int n = zoneCfg.CrossTieXCount;

                for (int i = 0; i < n; i++)
                {
                    double y = n == 1 ? 0.0 : yMin + (yMax - yMin) * i / (n - 1);
                    bool even = (i % 2) == 0;
                    var p0 = new ColumnPoint3D(even ? -xHoop : xHoop, y, zTieX);
                    var p1 = new ColumnPoint3D(even ? xHoop : -xHoop, y, zTieX);

                    plan.BarSets.Add(new ColumnBarSetPlan
                    {
                        Role = $"{groupX}-{i + 1}",
                        GroupName = groupX,
                        BarTypeName = zoneCfg.CrossTieXBarTypeName,
                        ShapeName = zoneCfg.CrossTieXShapeName,
                        UseCreateFromCurvesAsStirrupTie = true,
                        BarDiameter_mm = dTie,
                        Segments = new List<ColumnCurveSegment> { Line(p0, p1) },
                        Normal = normalZ,
                        LayoutRule = ColumnLayoutRule.MaximumSpacing,
                        ArrayLength_mm = arrLenZ,
                        Spacing_mm = zoneCfg.Spacing_mm,
                        BarsOnNormalSide = true,
                        IncludeFirstBar = true,
                        IncludeLastBar = true,
                        StartHookTypeName = zoneCfg.CrossTieStartHookTypeName,
                        EndHookTypeName = zoneCfg.CrossTieEndHookTypeName,
                        StartHookOrientation = ColumnHookOrientation.Right,
                        EndHookOrientation = ColumnHookOrientation.Right,
                        OverrideHookLengths = zoneCfg.OverrideCrossTieHookLengths,
                        StartHookLength_mm = zoneCfg.CrossTieStartHookLength_mm,
                        EndHookLength_mm = zoneCfg.CrossTieEndHookLength_mm,
                        BarCount = barCount
                    });
                }
            }
        }
    }

    private static List<ColumnCurveSegment> BuildLeftUHoopSegments(
        double xEndLeft,
        double xHoop,
        double yHoop,
        double rHoop,
        double xTan,
        double yTan,
        double z)
    {
        if (rHoop <= 1.0)
        {
            return new List<ColumnCurveSegment>
            {
                Line(new ColumnPoint3D(xEndLeft, -yHoop, z), new ColumnPoint3D(-xHoop, -yHoop, z)),
                Line(new ColumnPoint3D(-xHoop, -yHoop, z),   new ColumnPoint3D(-xHoop,  yHoop, z)),
                Line(new ColumnPoint3D(-xHoop,  yHoop, z),   new ColumnPoint3D(xEndLeft, yHoop, z))
            };
        }

        double offset = rHoop * Arc45Factor;
        var pBotEnd = new ColumnPoint3D(xEndLeft, -yHoop, z);
        var pBotTan = new ColumnPoint3D(-xTan, -yHoop, z);
        var pLeftBot = new ColumnPoint3D(-xHoop, -yTan, z);
        var pMidBot = new ColumnPoint3D(-xTan - offset, -yTan - offset, z);
        var pLeftTop = new ColumnPoint3D(-xHoop, yTan, z);
        var pTopTan = new ColumnPoint3D(-xTan, yHoop, z);
        var pMidTop = new ColumnPoint3D(-xTan - offset, yTan + offset, z);
        var pTopEnd = new ColumnPoint3D(xEndLeft, yHoop, z);

        return new List<ColumnCurveSegment>
        {
            Line(pBotEnd, pBotTan),
            Arc(pBotTan, pLeftBot, pMidBot),
            Line(pLeftBot, pLeftTop),
            Arc(pLeftTop, pTopTan, pMidTop),
            Line(pTopTan, pTopEnd)
        };
    }

    private static List<ColumnCurveSegment> BuildRightUHoopSegments(
        double xEndRight,
        double xHoop,
        double yHoop,
        double rHoop,
        double xTan,
        double yTan,
        double z)
    {
        if (rHoop <= 1.0)
        {
            return new List<ColumnCurveSegment>
            {
                Line(new ColumnPoint3D(xEndRight,  yHoop, z), new ColumnPoint3D(xHoop,  yHoop, z)),
                Line(new ColumnPoint3D(xHoop,  yHoop, z),     new ColumnPoint3D(xHoop, -yHoop, z)),
                Line(new ColumnPoint3D(xHoop, -yHoop, z),     new ColumnPoint3D(xEndRight, -yHoop, z))
            };
        }

        double offset = rHoop * Arc45Factor;
        var pTopEnd = new ColumnPoint3D(xEndRight, yHoop, z);
        var pTopTan = new ColumnPoint3D(xTan, yHoop, z);
        var pRightTop = new ColumnPoint3D(xHoop, yTan, z);
        var pMidTop = new ColumnPoint3D(xTan + offset, yTan + offset, z);
        var pRightBot = new ColumnPoint3D(xHoop, -yTan, z);
        var pBotTan = new ColumnPoint3D(xTan, -yHoop, z);
        var pMidBot = new ColumnPoint3D(xTan + offset, -yTan - offset, z);
        var pBotEnd = new ColumnPoint3D(xEndRight, -yHoop, z);

        return new List<ColumnCurveSegment>
        {
            Line(pTopEnd, pTopTan),
            Arc(pTopTan, pRightTop, pMidTop),
            Line(pRightTop, pRightBot),
            Arc(pRightBot, pBotTan, pMidBot),
            Line(pBotTan, pBotEnd)
        };
    }

    private static ColumnCurveSegment Line(ColumnPoint3D start, ColumnPoint3D end)
    {
        return new ColumnCurveSegment
        {
            Kind = ColumnCurveKind.Line,
            Start = start,
            End = end
        };
    }

    private static ColumnCurveSegment Arc(ColumnPoint3D start, ColumnPoint3D end, ColumnPoint3D mid)
    {
        return new ColumnCurveSegment
        {
            Kind = ColumnCurveKind.Arc,
            Start = start,
            End = end,
            MidPoint = mid
        };
    }

    private static int ComputeMaxSpacingCount(double arrayLength_mm, double spacing_mm)
    {
        return Math.Max(2, (int)Math.Ceiling(arrayLength_mm / spacing_mm) + 1);
    }

    private static void FinalizeSummary(ColumnPlan plan)
    {
        int totalSets = 0;
        int totalBars = 0;

        foreach (ColumnBarSetPlan set in plan.BarSets)
        {
            int bars = set.BarCount;
            totalSets++;
            totalBars += bars;

            plan.SetCountByType[set.BarTypeName] =
                plan.SetCountByType.TryGetValue(set.BarTypeName, out int sc) ? sc + 1 : 1;
            plan.BarCountByType[set.BarTypeName] =
                plan.BarCountByType.TryGetValue(set.BarTypeName, out int bc) ? bc + bars : bars;
        }

        plan.TotalSets = totalSets;
        plan.TotalBars = totalBars;
    }
}
