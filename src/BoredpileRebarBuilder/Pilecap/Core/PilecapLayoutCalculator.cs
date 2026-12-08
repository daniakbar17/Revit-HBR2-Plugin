using BoredpileRebarBuilder.Models;
using BoredpileRebarBuilder.Pilecap.Models;

namespace BoredpileRebarBuilder.Pilecap.Core;

/// <summary>
/// Pure C# geometric layout calculator for rectangular pilecap rebar.
/// All linear dimensions are in millimetres and angles are in degrees.
/// </summary>
public static class PilecapLayoutCalculator
{
    private const double Tolerance_mm = 1e-3;

    /// <summary>
    /// Computes the complete rebar layout plan for a rectangular pilecap host.
    /// </summary>
    public static PilecapPlan Calculate(PilecapGeometryInfo host, PilecapRebarConfig config)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(config);

        if (host.WidthX_mm <= 0)
            throw new ArgumentOutOfRangeException(nameof(host), "Pilecap WidthX_mm must be positive.");
        if (host.LengthY_mm <= 0)
            throw new ArgumentOutOfRangeException(nameof(host), "Pilecap LengthY_mm must be positive.");
        if (host.HeightZ_mm <= 0)
            throw new ArgumentOutOfRangeException(nameof(host), "Pilecap HeightZ_mm must be positive.");

        double cTop = config.UseHostCovers && host.CoverTop_mm > 0 ? host.CoverTop_mm : config.CoverTop_mm;
        double cBot = config.UseHostCovers && host.CoverBot_mm > 0 ? host.CoverBot_mm : config.CoverBot_mm;
        double cSide = config.UseHostCovers && host.CoverSide_mm > 0 ? host.CoverSide_mm : config.CoverSide_mm;

        if (host.WidthX_mm <= 2.0 * cSide)
            throw new InvalidOperationException("Pilecap width is too small for side covers.");
        if (host.LengthY_mm <= 2.0 * cSide)
            throw new InvalidOperationException("Pilecap length is too small for side covers.");
        if (host.HeightZ_mm <= cTop + cBot)
            throw new InvalidOperationException("Pilecap height is too small for top and bottom covers.");

        var plan = new PilecapPlan
        {
            Host = host,
            EffectiveCoverTop_mm = cTop,
            EffectiveCoverBot_mm = cBot,
            EffectiveCoverSide_mm = cSide
        };

        double w = host.WidthX_mm;
        double l = host.LengthY_mm;
        double h = host.HeightZ_mm;

        double dC1 = config.TopTransversal.BarDiameter_mm;
        double dC2 = config.TopLongitudinal.BarDiameter_mm;
        double dC3 = config.BottomLongitudinal.BarDiameter_mm;
        double dC4 = config.BottomTransversal.BarDiameter_mm;
        double dC6 = config.ShearTie.BarDiameter_mm;
        double dC7 = config.SupportChair.BarDiameter_mm;

        double xOuterPlane = w * 0.5 - cSide - dC6 - dC1 * 0.5;
        double xOuterLongPlane = w * 0.5 - cSide - dC6 - dC3 * 0.5;

        if (xOuterPlane <= 0 || xOuterLongPlane <= 0)
            throw new InvalidOperationException("Effective outer bar plane half-width must be positive.");

        BuildTopTransversal(config, l, h, cTop, cBot, cSide, dC1, dC2, xOuterPlane, plan);
        BuildTopLongitudinal(config, l, h, cTop, cBot, cSide, dC2, xOuterPlane, plan);
        BuildBottomLongitudinal(config, l, h, cTop, cBot, cSide, dC1, dC2, dC3, xOuterLongPlane, plan);
        BuildBottomTransversal(config, l, h, cBot, cSide, dC3, dC4, xOuterLongPlane, plan);
        BuildSideSkin(config, l, h, cTop, cBot, cSide, dC1, dC2, dC3, xOuterPlane, plan);
        BuildShearTies(host, config, w, l, h, cTop, cBot, cSide, dC6, plan);
        BuildSupportChairs(config, l, h, cSide, dC7, xOuterLongPlane, plan);

        if (config.MarkConfigs is { Count: > 0 })
        {
            plan.BarSets.RemoveAll(s => !RebarMarkConfig.IsMarkEnabled(config.MarkConfigs, s.BarTypeName));
        }

        FinalizeSummary(plan);
        return plan;
    }

    private static void BuildTopTransversal(
        PilecapRebarConfig config,
        double l,
        double h,
        double cTop,
        double cBot,
        double cSide,
        double dC1,
        double dC2,
        double xOuterPlane,
        PilecapPlan plan)
    {
        TopTransversalConfig cfg = config.TopTransversal;
        if (!cfg.Enabled)
            return;

        if (cfg.Spacing_mm <= 0)
            throw new ArgumentOutOfRangeException(nameof(config), "TopTransversal spacing must be positive.");

        double zTop = -cTop - dC2 - dC1 * 0.5;
        double zBot = -h + cBot;
        double y0 = -l * 0.5 + cSide + dC1 * 0.5;
        double arrLen = l - 2.0 * cSide - dC1;
        if (arrLen <= 0)
        {
            plan.Warnings.Add("Skipped C1 (TopTransversal): non-positive array length.");
            return;
        }

        plan.BarSets.Add(new PilecapBarSetPlan
        {
            Role = "TopTransversal",
            BarTypeName = cfg.BarTypeName,
            ShapeName = cfg.ShapeName,
            BarDiameter_mm = dC1,
            PolylinePoints = new List<LocalPoint3D>
            {
                new(-xOuterPlane, y0, zBot),
                new(-xOuterPlane, y0, zTop),
                new( xOuterPlane, y0, zTop),
                new( xOuterPlane, y0, zBot)
            },
            Normal = new LocalVector3D(0.0, 1.0, 0.0),
            LayoutRule = PilecapLayoutRule.MaximumSpacing,
            ArrayLength_mm = arrLen,
            Spacing_mm = cfg.Spacing_mm,
            BarsOnNormalSide = true,
            IncludeFirstBar = true,
            IncludeLastBar = true,
            TotalSlotCount = ComputeMaxSpacingCount(arrLen, cfg.Spacing_mm)
        });
    }

    private static void BuildTopLongitudinal(
        PilecapRebarConfig config,
        double l,
        double h,
        double cTop,
        double cBot,
        double cSide,
        double dC2,
        double xOuterPlane,
        PilecapPlan plan)
    {
        TopLongitudinalConfig cfg = config.TopLongitudinal;
        if (!cfg.Enabled)
            return;

        if (cfg.Spacing_mm <= 0)
            throw new ArgumentOutOfRangeException(nameof(config), "TopLongitudinal spacing must be positive.");

        double zTop = -cTop - dC2 * 0.5;
        double zBot = -h + cBot;
        double yMin = -l * 0.5 + cSide + dC2 * 0.5;
        double yMax = l * 0.5 - cSide - dC2 * 0.5;
        double arrLen = 2.0 * xOuterPlane;
        int count = ComputeMaxSpacingCount(arrLen, cfg.Spacing_mm);

        double singleBarLen = (l - 2.0 * cSide) + (h - cTop - cBot);
        bool shouldSplice = cfg.AutoSpliceIfExceedsMaxBarLength && singleBarLen > cfg.MaxBarLength_mm;

        if (!shouldSplice)
        {
            plan.BarSets.Add(new PilecapBarSetPlan
            {
                Role = "TopLongitudinal",
                BarTypeName = cfg.SegmentABarTypeName,
                ShapeName = cfg.UnsplicedShapeName,
                BarDiameter_mm = dC2,
                PolylinePoints = new List<LocalPoint3D>
                {
                    new(xOuterPlane, yMin, zBot),
                    new(xOuterPlane, yMin, zTop),
                    new(xOuterPlane, yMax, zTop),
                    new(xOuterPlane, yMax, zBot)
                },
                Normal = new LocalVector3D(-1.0, 0.0, 0.0),
                LayoutRule = PilecapLayoutRule.MaximumSpacing,
                ArrayLength_mm = arrLen,
                Spacing_mm = cfg.Spacing_mm,
                BarsOnNormalSide = true,
                IncludeFirstBar = true,
                IncludeLastBar = true,
                TotalSlotCount = count
            });
            return;
        }

        double yC2bEnd = Math.Min(yMax, -l * 0.5 + cSide + cfg.ShortSegmentOuterLength_mm);
        double yC2aStart = Math.Max(yMin, yC2bEnd - cfg.LapLength_mm);

        // C2a: north long L-segment
        plan.BarSets.Add(new PilecapBarSetPlan
        {
            Role = "TopLongitudinal-Long",
            BarTypeName = cfg.SegmentABarTypeName,
            ShapeName = cfg.ShapeName,
            BarDiameter_mm = dC2,
            PolylinePoints = new List<LocalPoint3D>
            {
                new(xOuterPlane, yC2aStart, zTop),
                new(xOuterPlane, yMax,      zTop),
                new(xOuterPlane, yMax,      zBot)
            },
            Normal = new LocalVector3D(-1.0, 0.0, 0.0),
            LayoutRule = PilecapLayoutRule.MaximumSpacing,
            ArrayLength_mm = arrLen,
            Spacing_mm = cfg.Spacing_mm,
            BarsOnNormalSide = true,
            IncludeFirstBar = true,
            IncludeLastBar = true,
            TotalSlotCount = count
        });

        // C2b: south short L-segment
        plan.BarSets.Add(new PilecapBarSetPlan
        {
            Role = "TopLongitudinal-Short",
            BarTypeName = cfg.SegmentBBarTypeName,
            ShapeName = cfg.ShapeName,
            BarDiameter_mm = dC2,
            PolylinePoints = new List<LocalPoint3D>
            {
                new(xOuterPlane, yMin,    zBot),
                new(xOuterPlane, yMin,    zTop),
                new(xOuterPlane, yC2bEnd, zTop)
            },
            Normal = new LocalVector3D(-1.0, 0.0, 0.0),
            LayoutRule = PilecapLayoutRule.MaximumSpacing,
            ArrayLength_mm = arrLen,
            Spacing_mm = cfg.Spacing_mm,
            BarsOnNormalSide = true,
            IncludeFirstBar = true,
            IncludeLastBar = true,
            TotalSlotCount = count
        });
    }

    private static void BuildBottomLongitudinal(
        PilecapRebarConfig config,
        double l,
        double h,
        double cTop,
        double cBot,
        double cSide,
        double dC1,
        double dC2,
        double dC3,
        double xOuterLongPlane,
        PilecapPlan plan)
    {
        BottomLongitudinalConfig cfg = config.BottomLongitudinal;
        if (!cfg.Enabled)
            return;

        if (cfg.Spacing_mm <= 0)
            throw new ArgumentOutOfRangeException(nameof(config), "BottomLongitudinal spacing must be positive.");

        double zBot = -h + cBot + dC3 * 0.5;
        double zLegTopMax = -cTop - dC2 - dC1;
        double zLegTop = Math.Min(zLegTopMax, -h + cBot + cfg.VerticalLegHeightFromBottom_mm);
        double arrLen = 2.0 * xOuterLongPlane;
        int count = ComputeMaxSpacingCount(arrLen, cfg.Spacing_mm);

        double yOuterMin = -l * 0.5 + cSide;
        double yOuterMax = l * 0.5 - cSide;
        double yCenterMin = yOuterMin + dC3 * 0.5;
        double yCenterMax = yOuterMax - dC3 * 0.5;

        // C3a: straight bottom bar
        plan.BarSets.Add(new PilecapBarSetPlan
        {
            Role = "BottomLongitudinal-Straight",
            BarTypeName = cfg.StraightBarTypeName,
            ShapeName = cfg.StraightShapeName,
            BarDiameter_mm = dC3,
            PolylinePoints = new List<LocalPoint3D>
            {
                new(xOuterLongPlane, yOuterMin, zBot),
                new(xOuterLongPlane, yOuterMax, zBot)
            },
            Normal = new LocalVector3D(-1.0, 0.0, 0.0),
            LayoutRule = PilecapLayoutRule.MaximumSpacing,
            ArrayLength_mm = arrLen,
            Spacing_mm = cfg.Spacing_mm,
            BarsOnNormalSide = true,
            IncludeFirstBar = true,
            IncludeLastBar = true,
            TotalSlotCount = count
        });

        double yShortEnd = Math.Min(yCenterMax, yOuterMin + cfg.SpliceShortOuterLength_mm);
        double yLongEnd = Math.Max(yOuterMin, yOuterMax - cfg.SpliceLongOuterLength_mm);

        // C3b: south short L-splice
        plan.BarSets.Add(new PilecapBarSetPlan
        {
            Role = "BottomLongitudinal-ShortSplice",
            BarTypeName = cfg.ShortSpliceBarTypeName,
            ShapeName = cfg.SpliceShapeName,
            BarDiameter_mm = dC3,
            PolylinePoints = new List<LocalPoint3D>
            {
                new(xOuterLongPlane, yShortEnd,  zBot),
                new(xOuterLongPlane, yCenterMin, zBot),
                new(xOuterLongPlane, yCenterMin, zLegTop)
            },
            Normal = new LocalVector3D(-1.0, 0.0, 0.0),
            LayoutRule = PilecapLayoutRule.MaximumSpacing,
            ArrayLength_mm = arrLen,
            Spacing_mm = cfg.Spacing_mm,
            BarsOnNormalSide = true,
            IncludeFirstBar = true,
            IncludeLastBar = true,
            TotalSlotCount = count
        });

        // C3c: north long L-splice
        plan.BarSets.Add(new PilecapBarSetPlan
        {
            Role = "BottomLongitudinal-LongSplice",
            BarTypeName = cfg.LongSpliceBarTypeName,
            ShapeName = cfg.SpliceShapeName,
            BarDiameter_mm = dC3,
            PolylinePoints = new List<LocalPoint3D>
            {
                new(xOuterLongPlane, yCenterMax, zLegTop),
                new(xOuterLongPlane, yCenterMax, zBot),
                new(xOuterLongPlane, yLongEnd,   zBot)
            },
            Normal = new LocalVector3D(-1.0, 0.0, 0.0),
            LayoutRule = PilecapLayoutRule.MaximumSpacing,
            ArrayLength_mm = arrLen,
            Spacing_mm = cfg.Spacing_mm,
            BarsOnNormalSide = true,
            IncludeFirstBar = true,
            IncludeLastBar = true,
            TotalSlotCount = count
        });
    }

    private static void BuildBottomTransversal(
        PilecapRebarConfig config,
        double l,
        double h,
        double cBot,
        double cSide,
        double dC3,
        double dC4,
        double xOuterLongPlane,
        PilecapPlan plan)
    {
        BottomTransversalConfig cfg = config.BottomTransversal;
        if (!cfg.Enabled)
            return;

        if (cfg.Spacing_mm <= 0)
            throw new ArgumentOutOfRangeException(nameof(config), "BottomTransversal spacing must be positive.");

        double zBot = -h + cBot + dC3 + dC4 * 0.5;
        double zLegTop = zBot + (cfg.LegTotalDim_mm - dC4 * 0.5);
        double yStart = -l * 0.5 + cSide + dC4 * 0.5;
        double arrLen = l - 2.0 * cSide - dC4;
        if (arrLen <= 0)
        {
            plan.Warnings.Add("Skipped C4 (BottomTransversal): non-positive array length.");
            return;
        }

        plan.BarSets.Add(new PilecapBarSetPlan
        {
            Role = "BottomTransversal",
            BarTypeName = cfg.BarTypeName,
            ShapeName = cfg.ShapeName,
            BarDiameter_mm = dC4,
            PolylinePoints = new List<LocalPoint3D>
            {
                new( xOuterLongPlane, yStart, zLegTop),
                new( xOuterLongPlane, yStart, zBot),
                new(-xOuterLongPlane, yStart, zBot),
                new(-xOuterLongPlane, yStart, zLegTop)
            },
            Normal = new LocalVector3D(0.0, 1.0, 0.0),
            LayoutRule = PilecapLayoutRule.MaximumSpacing,
            ArrayLength_mm = arrLen,
            Spacing_mm = cfg.Spacing_mm,
            BarsOnNormalSide = true,
            IncludeFirstBar = true,
            IncludeLastBar = true,
            TotalSlotCount = ComputeMaxSpacingCount(arrLen, cfg.Spacing_mm)
        });
    }

    private static void BuildSideSkin(
        PilecapRebarConfig config,
        double l,
        double h,
        double cTop,
        double cBot,
        double cSide,
        double dC1,
        double dC2,
        double dC3,
        double xOuterPlane,
        PilecapPlan plan)
    {
        SideSkinConfig cfg = config.SideSkin;
        if (!cfg.Enabled || cfg.CountPerFace <= 0)
            return;

        double zMinSafe = -h + cBot + dC3 + 20.0;
        double zMaxSafe = -cTop - dC2 - dC1 - 20.0;

        double c5ZBot = cfg.C5ZBottom_mm;
        double c5ZTop = cfg.C5ZTop_mm;
        if (h < Math.Abs(c5ZBot) + 200.0)
        {
            c5ZBot = Math.Max(c5ZBot, zMinSafe);
            c5ZTop = Math.Min(c5ZTop, zMaxSafe);
        }

        double c5ArrLenZ = c5ZTop - c5ZBot;
        if (c5ArrLenZ <= 0)
        {
            plan.Warnings.Add("Skipped C5 (SideSkin): non-positive vertical distribution span.");
        }
        else
        {
            double yFaceNorth = l * 0.5 - cfg.C5YInsetFromOuterFace_mm;
            double yTipNorth = yFaceNorth - cfg.C5LegIntoSpan_mm;
            double yFaceSouth = -yFaceNorth;
            double yTipSouth = -yTipNorth;

            // C5 South (-Y) end U-bar
            plan.BarSets.Add(new PilecapBarSetPlan
            {
                Role = "SideSkin-End-South",
                BarTypeName = cfg.EndBarTypeName,
                ShapeName = cfg.EndShapeName,
                BarDiameter_mm = cfg.BarDiameter_mm,
                PolylinePoints = new List<LocalPoint3D>
                {
                    new(-xOuterPlane, yTipSouth,  c5ZBot),
                    new(-xOuterPlane, yFaceSouth, c5ZBot),
                    new( xOuterPlane, yFaceSouth, c5ZBot),
                    new( xOuterPlane, yTipSouth,  c5ZBot)
                },
                Normal = new LocalVector3D(0.0, 0.0, 1.0),
                LayoutRule = PilecapLayoutRule.FixedNumber,
                ArrayLength_mm = c5ArrLenZ,
                FixedCount = cfg.CountPerFace,
                BarsOnNormalSide = true,
                IncludeFirstBar = true,
                IncludeLastBar = true,
                TotalSlotCount = cfg.CountPerFace
            });

            // C5 North (+Y) end U-bar
            plan.BarSets.Add(new PilecapBarSetPlan
            {
                Role = "SideSkin-End-North",
                BarTypeName = cfg.EndBarTypeName,
                ShapeName = cfg.EndShapeName,
                BarDiameter_mm = cfg.BarDiameter_mm,
                PolylinePoints = new List<LocalPoint3D>
                {
                    new(-xOuterPlane, yTipNorth,  c5ZBot),
                    new(-xOuterPlane, yFaceNorth, c5ZBot),
                    new( xOuterPlane, yFaceNorth, c5ZBot),
                    new( xOuterPlane, yTipNorth,  c5ZBot)
                },
                Normal = new LocalVector3D(0.0, 0.0, 1.0),
                LayoutRule = PilecapLayoutRule.FixedNumber,
                ArrayLength_mm = c5ArrLenZ,
                FixedCount = cfg.CountPerFace,
                BarsOnNormalSide = true,
                IncludeFirstBar = true,
                IncludeLastBar = true,
                TotalSlotCount = cfg.CountPerFace
            });
        }

        double c5aZBot = cfg.C5aZBottom_mm;
        double c5aZTop = cfg.C5aZTop_mm;
        if (h < Math.Abs(c5aZBot) + 200.0)
        {
            c5aZBot = Math.Max(c5aZBot, zMinSafe);
            c5aZTop = Math.Min(c5aZTop, zMaxSafe);
        }

        double c5aArrLenZ = c5aZTop - c5aZBot;
        double yExtent = Math.Min(
            l * 0.5 - cSide - 50.0,
            (l * 0.5 - cfg.C5YInsetFromOuterFace_mm) - cfg.C5LegIntoSpan_mm + cfg.C5aOverlapWithC5_mm);

        if (c5aArrLenZ <= 0 || yExtent <= 0)
        {
            plan.Warnings.Add("Skipped C5a (SideSkin): non-positive span or vertical distribution.");
            return;
        }

        // C5a West (-X) side straight bar
        plan.BarSets.Add(new PilecapBarSetPlan
        {
            Role = "SideSkin-Side-West",
            BarTypeName = cfg.SideBarTypeName,
            ShapeName = cfg.SideShapeName,
            BarDiameter_mm = cfg.BarDiameter_mm,
            PolylinePoints = new List<LocalPoint3D>
            {
                new(-xOuterPlane, -yExtent, c5aZBot),
                new(-xOuterPlane,  yExtent, c5aZBot)
            },
            Normal = new LocalVector3D(0.0, 0.0, 1.0),
            LayoutRule = PilecapLayoutRule.FixedNumber,
            ArrayLength_mm = c5aArrLenZ,
            FixedCount = cfg.CountPerFace,
            BarsOnNormalSide = true,
            IncludeFirstBar = true,
            IncludeLastBar = true,
            TotalSlotCount = cfg.CountPerFace
        });

        // C5a East (+X) side straight bar
        plan.BarSets.Add(new PilecapBarSetPlan
        {
            Role = "SideSkin-Side-East",
            BarTypeName = cfg.SideBarTypeName,
            ShapeName = cfg.SideShapeName,
            BarDiameter_mm = cfg.BarDiameter_mm,
            PolylinePoints = new List<LocalPoint3D>
            {
                new(xOuterPlane, -yExtent, c5aZBot),
                new(xOuterPlane,  yExtent, c5aZBot)
            },
            Normal = new LocalVector3D(0.0, 0.0, 1.0),
            LayoutRule = PilecapLayoutRule.FixedNumber,
            ArrayLength_mm = c5aArrLenZ,
            FixedCount = cfg.CountPerFace,
            BarsOnNormalSide = true,
            IncludeFirstBar = true,
            IncludeLastBar = true,
            TotalSlotCount = cfg.CountPerFace
        });
    }

    private static void BuildShearTies(
        PilecapGeometryInfo host,
        PilecapRebarConfig config,
        double w,
        double l,
        double h,
        double cTop,
        double cBot,
        double cSide,
        double dC6,
        PilecapPlan plan)
    {
        ShearTieConfig cfg = config.ShearTie;
        if (!cfg.Enabled)
            return;

        if (cfg.SpacingX_mm <= 0 || cfg.SpacingY_mm <= 0)
            throw new ArgumentOutOfRangeException(nameof(config), "ShearTie spacings must be positive.");

        double xFirst = -w * 0.5 + cSide + dC6 * 0.5;
        double arrLenX = w - 2.0 * cSide - dC6;
        if (arrLenX <= 0)
        {
            plan.Warnings.Add("Skipped C6 (ShearTie): non-positive X array length.");
            return;
        }

        int nSlots = ComputeMaxSpacingCount(arrLenX, cfg.SpacingX_mm);
        double stepX = nSlots > 1 ? arrLenX / (nSlots - 1) : 0.0;

        double yMax = l * 0.5 - cfg.RowEdgeMargin_mm;
        double yMin = -yMax;
        if (yMax < yMin)
        {
            plan.Warnings.Add("Skipped C6 (ShearTie): RowEdgeMargin_mm exceeds half length.");
            return;
        }

        for (double yRow = yMax; yRow >= yMin - Tolerance_mm; yRow -= cfg.SpacingY_mm)
        {
            var excluded = new List<int>();
            if (cfg.AutoCutoutAroundPilesAndPier)
            {
                for (int i = 0; i < nSlots; i++)
                {
                    double x = xFirst + i * stepX;
                    if (IsTieSlotExcluded(x, yRow, host, cfg))
                    {
                        excluded.Add(i);
                    }
                }
            }

            if (excluded.Count >= nSlots)
                continue;

            plan.BarSets.Add(new PilecapBarSetPlan
            {
                Role = $"ShearTie-Y{yRow:F0}",
                BarTypeName = cfg.BarTypeName,
                ShapeName = cfg.ShapeName,
                BarDiameter_mm = dC6,
                PolylinePoints = new List<LocalPoint3D>
                {
                    new(xFirst, yRow, -cTop),
                    new(xFirst, yRow, -h + cBot)
                },
                Normal = new LocalVector3D(1.0, 0.0, 0.0),
                LayoutRule = PilecapLayoutRule.MaximumSpacing,
                ArrayLength_mm = arrLenX,
                Spacing_mm = cfg.SpacingX_mm,
                BarsOnNormalSide = true,
                IncludeFirstBar = true,
                IncludeLastBar = true,
                StartHookTypeName = cfg.StartHookTypeName,
                EndHookTypeName = cfg.EndHookTypeName,
                StartHookOrientation = PilecapHookOrientation.Right,
                EndHookOrientation = PilecapHookOrientation.Right,
                ExcludedBarIndices = excluded,
                TotalSlotCount = nSlots
            });
        }
    }

    private static bool IsTieSlotExcluded(
        double x,
        double yRow,
        PilecapGeometryInfo host,
        ShearTieConfig cfg)
    {
        DetectedPierFootprint pier = host.DetectedPier;
        if (pier.HasPier &&
            yRow >= pier.MinY_mm && yRow <= pier.MaxY_mm &&
            x >= pier.MinX_mm - cfg.PierClearance_mm && x <= pier.MaxX_mm + cfg.PierClearance_mm)
        {
            return true;
        }

        foreach (DetectedPileFootprint pile in host.DetectedPiles)
        {
            if (Math.Abs(yRow - pile.LocalY_mm) > pile.Radius_mm)
                continue;

            if (Math.Abs(x - pile.LocalX_mm) <= pile.Radius_mm + cfg.PileClearance_mm)
                return true;

            if (cfg.ExcludeBeyondOuterPiles &&
                pile.LocalX_mm != 0.0 &&
                Math.Sign(x) == Math.Sign(pile.LocalX_mm) &&
                Math.Abs(x) >= Math.Abs(pile.LocalX_mm) - pile.Radius_mm - cfg.PileClearance_mm)
            {
                return true;
            }
        }

        return false;
    }

    private static void BuildSupportChairs(
        PilecapRebarConfig config,
        double l,
        double h,
        double cSide,
        double dC7,
        double xOuterLongPlane,
        PilecapPlan plan)
    {
        SupportChairConfig cfg = config.SupportChair;
        if (!cfg.Enabled)
            return;

        double zBot = -h + cfg.BottomOffset_mm;
        double zTop = -cfg.TopCover_mm - dC7 * 0.5;
        if (zTop <= zBot)
        {
            plan.Warnings.Add("Skipped C7 (SupportChair): top elevation is not above bottom elevation.");
            return;
        }

        double yTopHalf = Math.Max(25.0, (cfg.TopFlatDimD_mm - dC7) * 0.5);
        double maxXHalf = Math.Max(50.0, xOuterLongPlane - 300.0);
        double yClampLimit = Math.Max(0.0, l * 0.5 - cSide - yTopHalf - 100.0);

        foreach (ChairRowConfig row in cfg.Rows)
        {
            if (row.Count <= 0 || row.XSpan_mm <= 0)
            {
                plan.Warnings.Add($"Skipped C7 chair row '{row.Name}': invalid count or span.");
                continue;
            }

            double xHalf = Math.Min(row.XSpan_mm * 0.5, maxXHalf);
            double yCenter = Math.Clamp(row.YCenter_mm, -yClampLimit, yClampLimit);

            plan.BarSets.Add(new PilecapBarSetPlan
            {
                Role = string.IsNullOrWhiteSpace(row.Name) ? "SupportChair" : $"SupportChair-{row.Name}",
                BarTypeName = cfg.BarTypeName,
                ShapeName = cfg.ShapeName,
                BarDiameter_mm = dC7,
                PolylinePoints = new List<LocalPoint3D>
                {
                    new(xHalf, yCenter - yTopHalf, zBot),
                    new(xHalf, yCenter - yTopHalf, zTop),
                    new(xHalf, yCenter + yTopHalf, zTop),
                    new(xHalf, yCenter + yTopHalf, zBot)
                },
                Normal = new LocalVector3D(-1.0, 0.0, 0.0),
                LayoutRule = PilecapLayoutRule.FixedNumber,
                ArrayLength_mm = xHalf * 2.0,
                FixedCount = row.Count,
                BarsOnNormalSide = true,
                IncludeFirstBar = true,
                IncludeLastBar = true,
                StartHookTypeName = cfg.HookTypeName,
                EndHookTypeName = cfg.HookTypeName,
                StartHookOrientation = PilecapHookOrientation.Left,
                EndHookOrientation = PilecapHookOrientation.Left,
                StartHookRotation_deg = 90.0,
                EndHookRotation_deg = 270.0,
                TotalSlotCount = row.Count
            });
        }
    }

    private static int ComputeMaxSpacingCount(double arrayLength_mm, double spacing_mm)
    {
        return Math.Max(2, (int)Math.Ceiling(arrayLength_mm / spacing_mm) + 1);
    }

    private static void FinalizeSummary(PilecapPlan plan)
    {
        int totalSets = 0;
        int totalBars = 0;

        foreach (PilecapBarSetPlan set in plan.BarSets)
        {
            int bars = set.ActiveBarCount;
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
