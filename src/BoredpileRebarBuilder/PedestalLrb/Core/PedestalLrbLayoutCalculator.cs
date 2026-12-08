using BoredpileRebarBuilder.Models;
using BoredpileRebarBuilder.PedestalLrb.Models;

namespace BoredpileRebarBuilder.PedestalLrb.Core;

/// <summary>
/// Deterministic layout calculator for LRB Pedestal reinforcement (B1 LRB, B2, B3, B4, B5).
/// </summary>
public static class PedestalLrbLayoutCalculator
{
    public static PedestalLrbPlan Calculate(PedestalLrbGeometryInfo geom, PedestalLrbRebarConfig config)
    {
        ArgumentNullException.ThrowIfNull(geom);
        ArgumentNullException.ThrowIfNull(config);

        if (geom.LengthX_mm <= 100.0 || geom.WidthY_mm <= 100.0 || geom.HeightZ_mm <= 50.0)
            throw new ArgumentException("Dimensi pedestal tidak valid untuk pembesian.");

        double coverSide = config.UseHostCoverParameters && geom.CoverSide_mm > 0 ? geom.CoverSide_mm : config.CoverSide_mm;
        double clearCoreX = Math.Max(100.0, geom.LengthX_mm - 2.0 * coverSide);
        double clearCoreY = Math.Max(100.0, geom.WidthY_mm - 2.0 * coverSide);

        var plan = new PedestalLrbPlan
        {
            Geometry = geom
        };

        // 1. B1 LRB: Inverted U-bars spanning along Y, distributed along X (Normal = -X)
        if (config.B1.Enabled && config.B1.Quantity > 0)
        {
            double yHalf = Math.Max(40.0, geom.WidthY_mm * 0.5 - config.B1.SpanEndClearance_mm);
            double xHalf = Math.Max(40.0, geom.LengthX_mm * 0.5 - config.B1.ArraySideClearance_mm);
            double zTop = geom.HeightZ_mm - config.B1.TopClearance_mm;
            double zBot = -config.B1.BottomEmbedment_mm;

            if (zTop <= 20.0)
            {
                zTop = Math.Max(20.0, geom.HeightZ_mm - 50.0);
                plan.Warnings.Add($"B1 LRB zTop disesuaikan ke {zTop:F1} mm karena tinggi pedestal ({geom.HeightZ_mm:F1} mm) tipis.");
            }

            double arrayLen = config.B1.Quantity > 1 ? 2.0 * xHalf : 0.0;
            double xStart = config.B1.Quantity > 1 ? xHalf : 0.0;
            double spacing = config.B1.Quantity > 1 ? arrayLen / (config.B1.Quantity - 1) : 0.0;

            var setB1 = new PedestalLrbBarSetPlan
            {
                Role = "B1 LRB (U-Bar Arah Y)",
                BarTypeName = config.B1.BarTypeName,
                ShapeName = config.B1.ShapeName,
                BarDiameter_mm = config.B1.BarDiameter_mm,
                IsStirrupTie = false,
                LayoutRule = PedestalLrbLayoutRule.FixedNumber,
                Quantity = config.B1.Quantity,
                Spacing_mm = spacing,
                ArrayLength_mm = arrayLen,
                Normal = new PedestalLrbVector3D(-1, 0, 0),
                StartHookTypeName = config.B1.IncludeHooks ? config.B1.HookTypeName : null,
                EndHookTypeName = config.B1.IncludeHooks ? config.B1.HookTypeName : null,
                StartHookOrientation = config.B1.StartHookOrientation,
                EndHookOrientation = config.B1.EndHookOrientation,
                StartHookRotation_deg = config.B1.StartHookRotation_deg,
                EndHookRotation_deg = config.B1.EndHookRotation_deg,
                Segments = new List<PedestalLrbSegment>
                {
                    new(new PedestalLrbPoint3D(xStart,  yHalf, zBot), new PedestalLrbPoint3D(xStart,  yHalf, zTop)),
                    new(new PedestalLrbPoint3D(xStart,  yHalf, zTop), new PedestalLrbPoint3D(xStart, -yHalf, zTop)),
                    new(new PedestalLrbPoint3D(xStart, -yHalf, zTop), new PedestalLrbPoint3D(xStart, -yHalf, zBot))
                }
            };
            plan.BarSets.Add(setB1);
        }

        // 2. B2: Inverted U-bars spanning along X, distributed along Y (Normal = -Y)
        if (config.B2.Enabled && config.B2.Quantity > 0)
        {
            double xHalf = Math.Max(40.0, geom.LengthX_mm * 0.5 - config.B2.SpanEndClearance_mm);
            double yHalf = Math.Max(40.0, geom.WidthY_mm * 0.5 - config.B2.ArraySideClearance_mm);
            double zTop = geom.HeightZ_mm - config.B2.TopClearance_mm;
            double zBot = -config.B2.BottomEmbedment_mm;

            if (zTop <= 20.0)
            {
                zTop = Math.Max(20.0, geom.HeightZ_mm - 40.0);
                plan.Warnings.Add($"B2 zTop disesuaikan ke {zTop:F1} mm karena tinggi pedestal ({geom.HeightZ_mm:F1} mm) tipis.");
            }

            double arrayLen = config.B2.Quantity > 1 ? 2.0 * yHalf : 0.0;
            double yStart = config.B2.Quantity > 1 ? yHalf : 0.0;
            double spacing = config.B2.Quantity > 1 ? arrayLen / (config.B2.Quantity - 1) : 0.0;

            var setB2 = new PedestalLrbBarSetPlan
            {
                Role = "B2 (U-Bar Arah X)",
                BarTypeName = config.B2.BarTypeName,
                ShapeName = config.B2.ShapeName,
                BarDiameter_mm = config.B2.BarDiameter_mm,
                IsStirrupTie = false,
                LayoutRule = PedestalLrbLayoutRule.FixedNumber,
                Quantity = config.B2.Quantity,
                Spacing_mm = spacing,
                ArrayLength_mm = arrayLen,
                Normal = new PedestalLrbVector3D(0, -1, 0),
                StartHookTypeName = config.B2.IncludeHooks ? config.B2.HookTypeName : null,
                EndHookTypeName = config.B2.IncludeHooks ? config.B2.HookTypeName : null,
                StartHookOrientation = config.B2.StartHookOrientation,
                EndHookOrientation = config.B2.EndHookOrientation,
                StartHookRotation_deg = config.B2.StartHookRotation_deg,
                EndHookRotation_deg = config.B2.EndHookRotation_deg,
                Segments = new List<PedestalLrbSegment>
                {
                    new(new PedestalLrbPoint3D(-xHalf, yStart, zBot), new PedestalLrbPoint3D(-xHalf, yStart, zTop)),
                    new(new PedestalLrbPoint3D(-xHalf, yStart, zTop), new PedestalLrbPoint3D( xHalf, yStart, zTop)),
                    new(new PedestalLrbPoint3D( xHalf, yStart, zTop), new PedestalLrbPoint3D( xHalf, yStart, zBot))
                }
            };
            plan.BarSets.Add(setB2);
        }

        // 3. B3: Outer perimeter closed stirrup
        AddStirrupPlan(plan, "B3 (Sengkang Luar)", config.B3, clearCoreX, clearCoreY, geom.HeightZ_mm);

        // 4. B4: Inner stirrup (narrow X, full Y)
        AddStirrupPlan(plan, "B4 (Sengkang Dalam Y)", config.B4, clearCoreX, clearCoreY, geom.HeightZ_mm);

        // 5. B5: Inner stirrup (full X, narrow Y)
        AddStirrupPlan(plan, "B5 (Sengkang Dalam X)", config.B5, clearCoreX, clearCoreY, geom.HeightZ_mm);

        if (config.MarkConfigs is { Count: > 0 })
        {
            plan.BarSets.RemoveAll(s => !RebarMarkConfig.IsMarkEnabled(config.MarkConfigs, s.BarTypeName));
        }

        return plan;
    }

    private static void AddStirrupPlan(
        PedestalLrbPlan plan,
        string role,
        PedestalLrbStirrupConfig cfg,
        double clearCoreX,
        double clearCoreY,
        double heightZ_mm)
    {
        if (!cfg.Enabled || cfg.Quantity <= 0)
            return;

        double outerX = cfg.AutoScaleX
            ? Math.Max(120.0, clearCoreX * cfg.ScaleRatioX)
            : Math.Max(120.0, cfg.OuterWidthX_mm);

        double outerY = cfg.AutoScaleY
            ? Math.Max(120.0, clearCoreY * cfg.ScaleRatioY)
            : Math.Max(120.0, cfg.OuterWidthY_mm);

        double hx = Math.Max(30.0, (outerX - cfg.BarDiameter_mm) * 0.5);
        double hy = Math.Max(30.0, (outerY - cfg.BarDiameter_mm) * 0.5);
        double z = cfg.BottomOffset_mm;
        double arrayLen = cfg.Quantity > 1 ? (cfg.Quantity - 1) * cfg.Spacing_mm : 0.0;

        if (z + arrayLen > heightZ_mm - 20.0)
        {
            plan.Warnings.Add($"{role}: puncak sengkang ({z + arrayLen:F1} mm) mendekati/melewati tinggi pedestal ({heightZ_mm:F1} mm).");
        }

        var p0 = new PedestalLrbPoint3D(-hx, -hy, z);
        var p1 = new PedestalLrbPoint3D( hx, -hy, z);
        var p2 = new PedestalLrbPoint3D( hx,  hy, z);
        var p3 = new PedestalLrbPoint3D(-hx,  hy, z);

        plan.BarSets.Add(new PedestalLrbBarSetPlan
        {
            Role = role,
            BarTypeName = cfg.BarTypeName,
            ShapeName = cfg.ShapeName,
            BarDiameter_mm = cfg.BarDiameter_mm,
            IsStirrupTie = true,
            LayoutRule = cfg.Quantity > 1 ? PedestalLrbLayoutRule.NumberWithSpacing : PedestalLrbLayoutRule.FixedNumber,
            Quantity = cfg.Quantity,
            Spacing_mm = cfg.Spacing_mm,
            ArrayLength_mm = arrayLen,
            Normal = new PedestalLrbVector3D(0, 0, 1),
            StartHookTypeName = cfg.HookTypeName,
            EndHookTypeName = cfg.HookTypeName,
            StartHookOrientation = cfg.StartHookOrientation,
            EndHookOrientation = cfg.EndHookOrientation,
            StartHookRotation_deg = cfg.StartHookRotation_deg,
            EndHookRotation_deg = cfg.EndHookRotation_deg,
            Segments = new List<PedestalLrbSegment>
            {
                new(p0, p1),
                new(p1, p2),
                new(p2, p3),
                new(p3, p0)
            }
        });
    }
}
