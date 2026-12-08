using BoredpileRebarBuilder.Pierhead.Models;

namespace BoredpileRebarBuilder.Pierhead.Core;

/// <summary>
/// Pure C# deterministic CAD-based layout calculator for pierhead rebar.
/// All linear dimensions are in millimetres. Zero Revit API dependency.
/// </summary>
public static class PierheadLayoutCalculator
{
    public static PierheadPlan Calculate(PierheadGeometryInfo geom, PierheadRebarConfig cfg)
    {
        ArgumentNullException.ThrowIfNull(geom);
        ArgumentNullException.ThrowIfNull(cfg);

        ValidateInputs(geom, cfg);

        var plan = new PierheadPlan { Host = geom };

        double coverDelta = cfg.Cover_mm - 50.0;
        double halfBotX = geom.BottomWidthX_mm * 0.5;
        double halfMidX = geom.MidWidthX_mm * 0.5;
        double halfTopX = geom.TopWidthX_mm * 0.5;
        double halfBotY = geom.BottomWidthY_mm * 0.5;
        double halfTopY = geom.TopWidthY_mm * 0.5;
        double zTotal = geom.TotalHeight_mm;
        double zLower = geom.LowerHaunchHeight_mm;
        double zUpper = geom.UpperBlockHeight_mm;

        // Exact slope secants for perpendicular clear-cover setbacks on any pierhead geometry
        double sUx = Math.Max(0.0, (halfMidX - halfTopX) / zUpper);
        double secUx = Math.Sqrt(1.0 + sUx * sUx);
        double sLx = Math.Max(0.0, (halfMidX - halfBotX) / zLower);
        double secLx = Math.Sqrt(1.0 + sLx * sLx);
        double invSinLx = sLx > 1e-3 ? secLx / sLx : 1.0;
        double sLy = Math.Max(0.0, (halfTopY - halfBotY) / zLower);
        double secLy = Math.Sqrt(1.0 + sLy * sLy);

        double xCoreHalf = Math.Max(0.0, halfBotX - 150.0);
        double xCantStart = halfBotX;
        double xCantEnd = Math.Max(xCantStart, halfTopX - 150.0);
        double xEndTip = halfTopX;

        double r19 = cfg.D19_mm * 0.5;
        double minClear19 = cfg.Cover_mm + r19 + 1.0;

        double yTopBar = halfTopY - Math.Max(87.5 + coverDelta, minClear19);
        double yTopStirrup = halfTopY - Math.Max(75.0 + coverDelta, minClear19);
        double zTopBar = zTotal - Math.Max(64.0 + coverDelta, minClear19);
        double zTopStirrup = zTotal - Math.Max(70.0 + coverDelta, minClear19);
        double zMidBend = zLower + 25.0;
        double zTipTop = zLower + 615.0 * (zUpper / 1000.0);
        double zTipBot = geom.LowerHaunchZAtX(xEndTip) + Math.Max(80.0 + coverDelta, minClear19 * invSinLx);

        List<double> webYs = cfg.WebYOffsets_mm.Count > 0
            ? cfg.WebYOffsets_mm
            : new List<double> { -1550.0, -517.0, 517.0, 1550.0 };

        // 1. H1-1: 1 uniform set x 19 @150 over column core
        if (IsMarkEnabled(cfg, "H1-1") && cfg.H1_1_Count > 0)
        {
            double d = GetDiameter(cfg, "H1-1", cfg.D19_mm);
            double x0 = -xCoreHalf;
            plan.Sets.Add(new PierheadRebarSetSpec
            {
                Mark = "H1-1",
                Role = "H1-1-Core",
                Diameter_mm = d,
                UnitMassKgPerM = GetUnitMass(cfg, d),
                Kind = PierheadSetKind.Uniform,
                Style = PierheadBarStyle.StirrupTie,
                HookKind = PierheadHookKind.Stirrup135,
                ArrayCount = cfg.H1_1_Count,
                ArrayLength_mm = 2.0 * xCoreHalf,
                NormalDir = new Point3Mm(1.0, 0.0, 0.0),
                Curves = new List<PierheadBarCurve>
                {
                    Curve(new Point3Mm(x0, -yTopBar, zTopBar), new Point3Mm(x0, yTopBar, zTopBar))
                },
                InwardTarget0 = new Point3Mm(x0, -yTopBar, zTopBar - 200.0),
                InwardTarget1 = new Point3Mm(x0, yTopBar, zTopBar - 200.0)
            });
        }

        // 2. H1a: 4 uniform sets x 12 (paired +-25mm around |X| in [1500, 3150])
        if (IsMarkEnabled(cfg, "H1a") && cfg.H1a_PairsPerSide > 0)
        {
            double d = GetDiameter(cfg, "H1a", cfg.D19_mm);
            double mass = GetUnitMass(cfg, d);
            double arrLen = Math.Max(0.0, xCantEnd - xCantStart);
            double[] offsets = { -25.0, 25.0 };

            foreach (int side in new[] { -1, 1 })
            {
                string sideTag = side < 0 ? "NegX" : "PosX";
                foreach (double offset in offsets)
                {
                    string pairTag = offset < 0 ? "A" : "B";
                    double x0 = side < 0 ? -xCantEnd + offset : xCantStart + offset;
                    plan.Sets.Add(new PierheadRebarSetSpec
                    {
                        Mark = "H1a",
                        Role = $"H1a-{sideTag}-{pairTag}",
                        Diameter_mm = d,
                        UnitMassKgPerM = mass,
                        Kind = PierheadSetKind.Uniform,
                        Style = PierheadBarStyle.StirrupTie,
                        HookKind = PierheadHookKind.Stirrup135,
                        ArrayCount = cfg.H1a_PairsPerSide,
                        ArrayLength_mm = arrLen,
                        NormalDir = new Point3Mm(1.0, 0.0, 0.0),
                        Curves = new List<PierheadBarCurve>
                        {
                            Curve(new Point3Mm(x0, -yTopBar, zTopBar), new Point3Mm(x0, yTopBar, zTopBar))
                        },
                        InwardTarget0 = new Point3Mm(x0, -yTopBar, zTopBar - 200.0),
                        InwardTarget1 = new Point3Mm(x0, yTopBar, zTopBar - 200.0)
                    });
                }
            }
        }

        // 3. H1-2c: 1 uniform set x 19 (5-seg Y-Z U-stirrup)
        if (IsMarkEnabled(cfg, "H1-2c") && cfg.H1_2c_Count > 0)
        {
            double d = GetDiameter(cfg, "H1-2c", cfg.D19_mm);
            double minClr = cfg.Cover_mm + d * 0.5 + 1.0;
            double x0 = -xCoreHalf;
            double yBot = halfBotY - Math.Max(65.0 + coverDelta, minClr * secLy);
            double zBot = Math.Max(65.0 + coverDelta, minClr);

            plan.Sets.Add(new PierheadRebarSetSpec
            {
                Mark = "H1-2c",
                Role = "H1-2c-Core",
                Diameter_mm = d,
                UnitMassKgPerM = GetUnitMass(cfg, d),
                Kind = PierheadSetKind.Uniform,
                Style = PierheadBarStyle.StirrupTie,
                HookKind = PierheadHookKind.Stirrup135,
                ArrayCount = cfg.H1_2c_Count,
                ArrayLength_mm = 2.0 * xCoreHalf,
                NormalDir = new Point3Mm(1.0, 0.0, 0.0),
                Curves = new List<PierheadBarCurve>
                {
                    Curve(
                        new Point3Mm(x0, -yTopStirrup, zTopStirrup),
                        new Point3Mm(x0, -yTopStirrup, zMidBend),
                        new Point3Mm(x0, -yBot, zBot),
                        new Point3Mm(x0, yBot, zBot),
                        new Point3Mm(x0, yTopStirrup, zMidBend),
                        new Point3Mm(x0, yTopStirrup, zTopStirrup))
                },
                InwardTarget0 = new Point3Mm(x0, -yTopStirrup + 200.0, zTopStirrup),
                InwardTarget1 = new Point3Mm(x0, yTopStirrup - 200.0, zTopStirrup)
            });
        }

        // 4. H1-2b: 2 VARYING sets x 12 (|X| in [1500, 3150])
        if (IsMarkEnabled(cfg, "H1-2b") && cfg.H1_2b_CountPerSide > 0)
        {
            double d = GetDiameter(cfg, "H1-2b", cfg.D19_mm);
            double mass = GetUnitMass(cfg, d);
            double minClr = cfg.Cover_mm + d * 0.5 + 1.0;
            int n = cfg.H1_2b_CountPerSide;

            foreach (int side in new[] { -1, 1 })
            {
                string sideTag = side < 0 ? "NegX" : "PosX";
                var curves = new List<PierheadBarCurve>(n);
                for (int i = 0; i < n; i++)
                {
                    double ax = Interpolate(xCantStart, xCantEnd, i, n);
                    double x = side * ax;
                    double zBot = geom.LowerHaunchZAtX(ax) + Math.Max(78.0 + coverDelta, minClr * invSinLx);
                    double yBot = geom.LowerHalfWidthYAtZ(zBot) - Math.Max(66.0 + coverDelta, minClr * secLy);

                    curves.Add(Curve(
                        new Point3Mm(x, -yTopStirrup, zTopStirrup),
                        new Point3Mm(x, -yTopStirrup, zMidBend),
                        new Point3Mm(x, -yBot, zBot),
                        new Point3Mm(x, yBot, zBot),
                        new Point3Mm(x, yTopStirrup, zMidBend),
                        new Point3Mm(x, yTopStirrup, zTopStirrup)));
                }

                double xRef = side * xCantStart;
                plan.Sets.Add(new PierheadRebarSetSpec
                {
                    Mark = "H1-2b",
                    Role = $"H1-2b-{sideTag}",
                    Diameter_mm = d,
                    UnitMassKgPerM = mass,
                    Kind = PierheadSetKind.Varying,
                    Style = PierheadBarStyle.StirrupTie,
                    HookKind = PierheadHookKind.Stirrup135,
                    ArrayCount = n,
                    ArrayLength_mm = Math.Max(0.0, xCantEnd - xCantStart),
                    NormalDir = new Point3Mm(1.0, 0.0, 0.0),
                    Curves = curves,
                    InwardTarget0 = new Point3Mm(xRef, -yTopStirrup + 200.0, zTopStirrup),
                    InwardTarget1 = new Point3Mm(xRef, yTopStirrup - 200.0, zTopStirrup)
                });
            }
        }

        // 5. H1-2a: 2 SINGLE sets (|X| = 3300)
        if (IsMarkEnabled(cfg, "H1-2a"))
        {
            double d = GetDiameter(cfg, "H1-2a", cfg.D19_mm);
            double mass = GetUnitMass(cfg, d);
            double minClr = cfg.Cover_mm + d * 0.5 + 1.0;
            double yBot = geom.LowerHalfWidthYAtZ(zTipBot) - Math.Max(66.0 + coverDelta, minClr * secLy);

            foreach (int side in new[] { -1, 1 })
            {
                string sideTag = side < 0 ? "NegX" : "PosX";
                double x = side * xEndTip;
                plan.Sets.Add(new PierheadRebarSetSpec
                {
                    Mark = "H1-2a",
                    Role = $"H1-2a-{sideTag}",
                    Diameter_mm = d,
                    UnitMassKgPerM = mass,
                    Kind = PierheadSetKind.Single,
                    Style = PierheadBarStyle.StirrupTie,
                    HookKind = PierheadHookKind.Stirrup135,
                    ArrayCount = 1,
                    ArrayLength_mm = 0.0,
                    NormalDir = new Point3Mm(1.0, 0.0, 0.0),
                    Curves = new List<PierheadBarCurve>
                    {
                        Curve(
                            new Point3Mm(x, -yTopStirrup, zTipTop),
                            new Point3Mm(x, -yTopStirrup, zMidBend),
                            new Point3Mm(x, -yBot, zTipBot),
                            new Point3Mm(x, yBot, zTipBot),
                            new Point3Mm(x, yTopStirrup, zMidBend),
                            new Point3Mm(x, yTopStirrup, zTipTop))
                    },
                    InwardTarget0 = new Point3Mm(x, -yTopStirrup + 200.0, zTipTop),
                    InwardTarget1 = new Point3Mm(x, yTopStirrup - 200.0, zTipTop)
                });
            }
        }

        // 6. H2-1: 1 uniform set x 34 D32 (Standard 135° inward -Z)
        if (IsMarkEnabled(cfg, "H2-1") && cfg.H2_1_Count > 0)
        {
            double d = GetDiameter(cfg, "H2-1", cfg.D32_mm);
            double minClr = cfg.Cover_mm + d * 0.5 + 1.0;
            double z = zTotal - Math.Max(98.0 + coverDelta, minClr);
            double xHalf = Math.Min(halfTopX - 85.0 - coverDelta, geom.UpperHalfWidthXAtZ(z) - minClr * secUx);
            double yHalf = halfTopY - Math.Max(130.0 + coverDelta, minClr);

            plan.Sets.Add(new PierheadRebarSetSpec
            {
                Mark = "H2-1",
                Role = "H2-1-TopMain",
                Diameter_mm = d,
                UnitMassKgPerM = GetUnitMass(cfg, d),
                Kind = PierheadSetKind.Uniform,
                Style = PierheadBarStyle.Standard,
                HookKind = PierheadHookKind.Standard135,
                ArrayCount = cfg.H2_1_Count,
                ArrayLength_mm = 2.0 * yHalf,
                NormalDir = new Point3Mm(0.0, 1.0, 0.0),
                Curves = new List<PierheadBarCurve>
                {
                    Curve(new Point3Mm(-xHalf, -yHalf, z), new Point3Mm(xHalf, -yHalf, z))
                },
                InwardTarget0 = new Point3Mm(-xHalf, -yHalf, z - 200.0),
                InwardTarget1 = new Point3Mm(xHalf, -yHalf, z - 200.0)
            });
        }

        // 7. H2-2: 1 uniform set x 14 D32 (Standard straight)
        if (IsMarkEnabled(cfg, "H2-2") && cfg.H2_2_Count > 0)
        {
            double d = GetDiameter(cfg, "H2-2", cfg.D32_mm);
            double minClr = cfg.Cover_mm + d * 0.5 + 1.0;
            double z = zTotal - Math.Max(165.0 + coverDelta, minClr);
            double xHalf = Math.Min(halfTopX - 50.0 - coverDelta, geom.UpperHalfWidthXAtZ(z) - minClr * secUx);
            double yHalf = halfTopY - Math.Max(200.0 + coverDelta, minClr);

            plan.Sets.Add(new PierheadRebarSetSpec
            {
                Mark = "H2-2",
                Role = "H2-2-TopLayer2",
                Diameter_mm = d,
                UnitMassKgPerM = GetUnitMass(cfg, d),
                Kind = PierheadSetKind.Uniform,
                Style = PierheadBarStyle.Standard,
                HookKind = PierheadHookKind.None,
                ArrayCount = cfg.H2_2_Count,
                ArrayLength_mm = 2.0 * yHalf,
                NormalDir = new Point3Mm(0.0, 1.0, 0.0),
                Curves = new List<PierheadBarCurve>
                {
                    Curve(new Point3Mm(-xHalf, -yHalf, z), new Point3Mm(xHalf, -yHalf, z))
                }
            });
        }

        // 8. H3: 1 uniform set x 24 (5-seg X-Z U-stirrup)
        if (IsMarkEnabled(cfg, "H3") && cfg.H3_Count > 0)
        {
            double d = GetDiameter(cfg, "H3", cfg.D19_mm);
            double minClr = cfg.Cover_mm + d * 0.5 + 1.0;
            double xTop = halfTopX - Math.Max(75.0 + coverDelta, minClr * secUx);
            double zTop = zTotal - Math.Max(90.0 + coverDelta, minClr);
            double xMid = halfMidX - Math.Max(105.0 + coverDelta, minClr * secLx);
            double zMid = zLower + 45.0;
            double xBot = halfBotX - Math.Max(55.0 + coverDelta, minClr * secLx);
            double zBot = Math.Max(92.0 + coverDelta, minClr);
            double yHalf = halfBotY - Math.Max(140.0 + coverDelta, minClr * secLy);

            plan.Sets.Add(new PierheadRebarSetSpec
            {
                Mark = "H3",
                Role = "H3-LongitudinalStirrup",
                Diameter_mm = d,
                UnitMassKgPerM = GetUnitMass(cfg, d),
                Kind = PierheadSetKind.Uniform,
                Style = PierheadBarStyle.StirrupTie,
                HookKind = PierheadHookKind.Stirrup135,
                ArrayCount = cfg.H3_Count,
                ArrayLength_mm = 2.0 * yHalf,
                NormalDir = new Point3Mm(0.0, 1.0, 0.0),
                Curves = new List<PierheadBarCurve>
                {
                    Curve(
                        new Point3Mm(-xTop, -yHalf, zTop),
                        new Point3Mm(-xMid, -yHalf, zMid),
                        new Point3Mm(-xBot, -yHalf, zBot),
                        new Point3Mm(xBot, -yHalf, zBot),
                        new Point3Mm(xMid, -yHalf, zMid),
                        new Point3Mm(xTop, -yHalf, zTop))
                },
                InwardTarget0 = new Point3Mm(-xTop + 200.0, -yHalf, zTop),
                InwardTarget1 = new Point3Mm(xTop - 200.0, -yHalf, zTop)
            });
        }

        // 9. H4-1: 2 VARYING sets x 6 (y = +-2155, Z = 1575..2325)
        if (IsMarkEnabled(cfg, "H4-1") && cfg.H4_1_LevelsPerSide > 0)
        {
            double d = GetDiameter(cfg, "H4-1", cfg.D19_mm);
            double mass = GetUnitMass(cfg, d);
            double minClr = cfg.Cover_mm + d * 0.5 + 1.0;
            double xSetback = Math.Max(85.0 + coverDelta, minClr * secUx);
            int n = cfg.H4_1_LevelsPerSide;
            double zStart = zLower + 75.0;
            double zEnd = zTotal - 175.0;
            double yAbs = halfTopY - Math.Max(95.0 + coverDelta, minClr);

            foreach (int side in new[] { -1, 1 })
            {
                string sideTag = side < 0 ? "NegY" : "PosY";
                double y = side * yAbs;
                var curves = new List<PierheadBarCurve>(n);
                for (int i = 0; i < n; i++)
                {
                    double z = Interpolate(zStart, zEnd, i, n);
                    double xHalf = geom.UpperHalfWidthXAtZ(z) - xSetback;
                    curves.Add(Curve(new Point3Mm(-xHalf, y, z), new Point3Mm(xHalf, y, z)));
                }

                double xRef = geom.UpperHalfWidthXAtZ(zStart) - xSetback;
                plan.Sets.Add(new PierheadRebarSetSpec
                {
                    Mark = "H4-1",
                    Role = $"H4-1-{sideTag}",
                    Diameter_mm = d,
                    UnitMassKgPerM = mass,
                    Kind = PierheadSetKind.Varying,
                    Style = PierheadBarStyle.StirrupTie,
                    HookKind = PierheadHookKind.Stirrup135,
                    ArrayCount = n,
                    ArrayLength_mm = Math.Max(0.0, zEnd - zStart),
                    NormalDir = new Point3Mm(0.0, 0.0, 1.0),
                    Curves = curves,
                    InwardTarget0 = new Point3Mm(-xRef, 0.0, zStart),
                    InwardTarget1 = new Point3Mm(xRef, 0.0, zStart)
                });
            }
        }

        // 10. H4-2: 2 VARYING sets x 9 (y = +-lowerY(z)-78, Z = 225..1425)
        if (IsMarkEnabled(cfg, "H4-2") && cfg.H4_2_LevelsPerSide > 0)
        {
            double d = GetDiameter(cfg, "H4-2", cfg.D19_mm);
            double mass = GetUnitMass(cfg, d);
            double minClr = cfg.Cover_mm + d * 0.5 + 1.0;
            double xSetback = Math.Max(110.0 + coverDelta, minClr * secLx);
            double ySetback = Math.Max(78.0 + coverDelta, minClr * secLy);
            int n = cfg.H4_2_LevelsPerSide;
            double zStart = 225.0 + coverDelta;
            double zEnd = zLower - 75.0;

            foreach (int side in new[] { -1, 1 })
            {
                string sideTag = side < 0 ? "NegY" : "PosY";
                var curves = new List<PierheadBarCurve>(n);
                for (int i = 0; i < n; i++)
                {
                    double z = Interpolate(zStart, zEnd, i, n);
                    double y = side * (geom.LowerHalfWidthYAtZ(z) - ySetback);
                    double xHalf = geom.LowerHalfWidthXAtZ(z) - xSetback;
                    curves.Add(Curve(new Point3Mm(-xHalf, y, z), new Point3Mm(xHalf, y, z)));
                }

                double xRef = geom.LowerHalfWidthXAtZ(zStart) - xSetback;
                plan.Sets.Add(new PierheadRebarSetSpec
                {
                    Mark = "H4-2",
                    Role = $"H4-2-{sideTag}",
                    Diameter_mm = d,
                    UnitMassKgPerM = mass,
                    Kind = PierheadSetKind.Varying,
                    Style = PierheadBarStyle.StirrupTie,
                    HookKind = PierheadHookKind.Stirrup135,
                    ArrayCount = n,
                    ArrayLength_mm = Math.Max(0.0, zEnd - zStart),
                    NormalDir = new Point3Mm(0.0, 0.0, 1.0),
                    Curves = curves,
                    InwardTarget0 = new Point3Mm(-xRef, 0.0, zStart),
                    InwardTarget1 = new Point3Mm(xRef, 0.0, zStart)
                });
            }
        }

        // 11. H4a-1: 4 VARYING sets x 3 (webYs, Z = 1650..2250)
        if (IsMarkEnabled(cfg, "H4a-1") && cfg.H4a_1_LevelsPerWeb > 0)
        {
            double d = GetDiameter(cfg, "H4a-1", cfg.D19_mm);
            double mass = GetUnitMass(cfg, d);
            double minClr = cfg.Cover_mm + d * 0.5 + 1.0;
            double xSetback = Math.Max(85.0 + coverDelta, minClr * secUx);
            int n = cfg.H4a_1_LevelsPerWeb;
            double zStart = zLower + 150.0;
            double zEnd = zTotal - 250.0;

            for (int w = 0; w < webYs.Count; w++)
            {
                double wy = webYs[w];
                var curves = new List<PierheadBarCurve>(n);
                for (int i = 0; i < n; i++)
                {
                    double z = Interpolate(zStart, zEnd, i, n);
                    double xHalf = geom.UpperHalfWidthXAtZ(z) - xSetback;
                    curves.Add(Curve(new Point3Mm(-xHalf, wy, z), new Point3Mm(xHalf, wy, z)));
                }

                double xRef = geom.UpperHalfWidthXAtZ(zStart) - xSetback;
                plan.Sets.Add(new PierheadRebarSetSpec
                {
                    Mark = "H4a-1",
                    Role = $"H4a-1-Web{w + 1}",
                    Diameter_mm = d,
                    UnitMassKgPerM = mass,
                    Kind = PierheadSetKind.Varying,
                    Style = PierheadBarStyle.StirrupTie,
                    HookKind = PierheadHookKind.Stirrup135,
                    ArrayCount = n,
                    ArrayLength_mm = Math.Max(0.0, zEnd - zStart),
                    NormalDir = new Point3Mm(0.0, 0.0, 1.0),
                    Curves = curves,
                    InwardTarget0 = new Point3Mm(-xRef, 0.0, zStart),
                    InwardTarget1 = new Point3Mm(xRef, 0.0, zStart)
                });
            }
        }

        // 12. H4a-2: 4 VARYING sets x 5 (webYs, Z = 225..1425)
        if (IsMarkEnabled(cfg, "H4a-2") && cfg.H4a_2_LevelsPerWeb > 0)
        {
            double d = GetDiameter(cfg, "H4a-2", cfg.D19_mm);
            double mass = GetUnitMass(cfg, d);
            double minClr = cfg.Cover_mm + d * 0.5 + 1.0;
            double xSetback = Math.Max(110.0 + coverDelta, minClr * secLx);
            int n = cfg.H4a_2_LevelsPerWeb;
            double zStart = 225.0 + coverDelta;
            double zEnd = zLower - 75.0;

            for (int w = 0; w < webYs.Count; w++)
            {
                double wy = webYs[w];
                var curves = new List<PierheadBarCurve>(n);
                for (int i = 0; i < n; i++)
                {
                    double z = Interpolate(zStart, zEnd, i, n);
                    double xHalf = geom.LowerHalfWidthXAtZ(z) - xSetback;
                    curves.Add(Curve(new Point3Mm(-xHalf, wy, z), new Point3Mm(xHalf, wy, z)));
                }

                double xRef = geom.LowerHalfWidthXAtZ(zStart) - xSetback;
                plan.Sets.Add(new PierheadRebarSetSpec
                {
                    Mark = "H4a-2",
                    Role = $"H4a-2-Web{w + 1}",
                    Diameter_mm = d,
                    UnitMassKgPerM = mass,
                    Kind = PierheadSetKind.Varying,
                    Style = PierheadBarStyle.StirrupTie,
                    HookKind = PierheadHookKind.Stirrup135,
                    ArrayCount = n,
                    ArrayLength_mm = Math.Max(0.0, zEnd - zStart),
                    NormalDir = new Point3Mm(0.0, 0.0, 1.0),
                    Curves = curves,
                    InwardTarget0 = new Point3Mm(-xRef, 0.0, zStart),
                    InwardTarget1 = new Point3Mm(xRef, 0.0, zStart)
                });
            }
        }

        // 13. H5a: 2 VARYING sets x 6 (|X| upper taper - 75, 800mm legs inward, yHalf = 2165)
        if (IsMarkEnabled(cfg, "H5a") && cfg.H5a_LevelsPerSide > 0)
        {
            double d = GetDiameter(cfg, "H5a", cfg.D19_mm);
            double mass = GetUnitMass(cfg, d);
            double minClr = cfg.Cover_mm + d * 0.5 + 1.0;
            double xSetback = Math.Max(75.0 + coverDelta, minClr * secUx);
            int n = cfg.H5a_LevelsPerSide;
            double zStart = zLower + 75.0;
            double zEnd = zTotal - 175.0;
            double yHalf = halfTopY - Math.Max(85.0 + coverDelta, minClr);

            foreach (int side in new[] { -1, 1 })
            {
                string sideTag = side < 0 ? "NegX" : "PosX";
                var curves = new List<PierheadBarCurve>(n);
                for (int i = 0; i < n; i++)
                {
                    double z = Interpolate(zStart, zEnd, i, n);
                    double xFace = geom.UpperHalfWidthXAtZ(z) - xSetback;
                    double xOuter = side * xFace;
                    double xInner = side * (xFace - cfg.H5_LegLength_mm);
                    curves.Add(Curve(
                        new Point3Mm(xInner, -yHalf, z),
                        new Point3Mm(xOuter, -yHalf, z),
                        new Point3Mm(xOuter, yHalf, z),
                        new Point3Mm(xInner, yHalf, z)));
                }

                plan.Sets.Add(new PierheadRebarSetSpec
                {
                    Mark = "H5a",
                    Role = $"H5a-{sideTag}",
                    Diameter_mm = d,
                    UnitMassKgPerM = mass,
                    Kind = PierheadSetKind.Varying,
                    Style = PierheadBarStyle.Standard,
                    HookKind = PierheadHookKind.None,
                    ArrayCount = n,
                    ArrayLength_mm = Math.Max(0.0, zEnd - zStart),
                    NormalDir = new Point3Mm(0.0, 0.0, 1.0),
                    Curves = curves
                });
            }
        }

        // 14. H5b: 2 VARYING sets x 9 (|X| lower slope - 108, 800mm legs inward, yHalf = lowerY(z) - 78)
        if (IsMarkEnabled(cfg, "H5b") && cfg.H5b_LevelsPerSide > 0)
        {
            double d = GetDiameter(cfg, "H5b", cfg.D19_mm);
            double mass = GetUnitMass(cfg, d);
            double minClr = cfg.Cover_mm + d * 0.5 + 1.0;
            double xSetback = Math.Max(108.0 + coverDelta, minClr * secLx);
            double ySetback = Math.Max(78.0 + coverDelta, minClr * secLy);
            int n = cfg.H5b_LevelsPerSide;
            double zStart = 225.0 + coverDelta;
            double zEnd = zLower - 75.0;

            foreach (int side in new[] { -1, 1 })
            {
                string sideTag = side < 0 ? "NegX" : "PosX";
                var curves = new List<PierheadBarCurve>(n);
                for (int i = 0; i < n; i++)
                {
                    double z = Interpolate(zStart, zEnd, i, n);
                    double xFace = geom.LowerHalfWidthXAtZ(z) - xSetback;
                    double yHalf = geom.LowerHalfWidthYAtZ(z) - ySetback;
                    double xOuter = side * xFace;
                    double xInner = side * (xFace - cfg.H5_LegLength_mm);
                    curves.Add(Curve(
                        new Point3Mm(xInner, -yHalf, z),
                        new Point3Mm(xOuter, -yHalf, z),
                        new Point3Mm(xOuter, yHalf, z),
                        new Point3Mm(xInner, yHalf, z)));
                }

                plan.Sets.Add(new PierheadRebarSetSpec
                {
                    Mark = "H5b",
                    Role = $"H5b-{sideTag}",
                    Diameter_mm = d,
                    UnitMassKgPerM = mass,
                    Kind = PierheadSetKind.Varying,
                    Style = PierheadBarStyle.Standard,
                    HookKind = PierheadHookKind.None,
                    ArrayCount = n,
                    ArrayLength_mm = Math.Max(0.0, zEnd - zStart),
                    NormalDir = new Point3Mm(0.0, 0.0, 1.0),
                    Curves = curves
                });
            }
        }

        // 15. H6-2: 4 uniform sets x 19 (webYs, Z in [72, 2436], X in [-1350, +1350])
        if (IsMarkEnabled(cfg, "H6-2") && cfg.H6_2_CountPerWeb > 0)
        {
            double d = GetDiameter(cfg, "H6-2", cfg.D19_mm);
            double mass = GetUnitMass(cfg, d);
            double x0 = -xCoreHalf;
            double zBot = 72.0 + coverDelta;

            for (int w = 0; w < webYs.Count; w++)
            {
                double wy = webYs[w];
                int ySign = wy < 0 ? 1 : -1;
                plan.Sets.Add(new PierheadRebarSetSpec
                {
                    Mark = "H6-2",
                    Role = $"H6-2-Web{w + 1}",
                    Diameter_mm = d,
                    UnitMassKgPerM = mass,
                    Kind = PierheadSetKind.Uniform,
                    Style = PierheadBarStyle.StirrupTie,
                    HookKind = PierheadHookKind.Stirrup135,
                    ArrayCount = cfg.H6_2_CountPerWeb,
                    ArrayLength_mm = 2.0 * xCoreHalf,
                    NormalDir = new Point3Mm(1.0, 0.0, 0.0),
                    Curves = new List<PierheadBarCurve>
                    {
                        Curve(new Point3Mm(x0, wy, zBot), new Point3Mm(x0, wy, zTopBar))
                    },
                    InwardTarget0 = new Point3Mm(x0, wy + ySign * 200.0, zBot),
                    InwardTarget1 = new Point3Mm(x0, wy + ySign * 200.0, zTopBar),
                    PreferredHookYSign = ySign
                });
            }
        }

        // 16. H6-1: 8 VARYING sets x 12 (2 sides x 4 webYs, |X| in [1500, 3150], zBot = slope + 80 .. 2436)
        if (IsMarkEnabled(cfg, "H6-1") && cfg.H6_1_CountPerWebPerSide > 0)
        {
            double d = GetDiameter(cfg, "H6-1", cfg.D19_mm);
            double mass = GetUnitMass(cfg, d);
            double minClr = cfg.Cover_mm + d * 0.5 + 1.0;
            double zBotOffset = Math.Max(80.0 + coverDelta, minClr * invSinLx);
            int n = cfg.H6_1_CountPerWebPerSide;

            foreach (int side in new[] { -1, 1 })
            {
                string sideTag = side < 0 ? "NegX" : "PosX";
                for (int w = 0; w < webYs.Count; w++)
                {
                    double wy = webYs[w];
                    int ySign = wy < 0 ? 1 : -1;
                    var curves = new List<PierheadBarCurve>(n);
                    for (int i = 0; i < n; i++)
                    {
                        double ax = Interpolate(xCantStart, xCantEnd, i, n);
                        double x = side * ax;
                        double zBot = geom.LowerHaunchZAtX(ax) + zBotOffset;
                        curves.Add(Curve(new Point3Mm(x, wy, zBot), new Point3Mm(x, wy, zTopBar)));
                    }

                    double xRef = side * xCantStart;
                    double zRef = geom.LowerHaunchZAtX(xCantStart) + zBotOffset;
                    plan.Sets.Add(new PierheadRebarSetSpec
                    {
                        Mark = "H6-1",
                        Role = $"H6-1-{sideTag}-Web{w + 1}",
                        Diameter_mm = d,
                        UnitMassKgPerM = mass,
                        Kind = PierheadSetKind.Varying,
                        Style = PierheadBarStyle.StirrupTie,
                        HookKind = PierheadHookKind.Stirrup135,
                        ArrayCount = n,
                        ArrayLength_mm = Math.Max(0.0, xCantEnd - xCantStart),
                        NormalDir = new Point3Mm(1.0, 0.0, 0.0),
                        Curves = curves,
                        InwardTarget0 = new Point3Mm(xRef, wy + ySign * 200.0, zRef),
                        InwardTarget1 = new Point3Mm(xRef, wy + ySign * 200.0, zTopBar),
                        PreferredHookYSign = ySign
                    });
                }
            }
        }

        // 17. H6-1a: 8 SINGLE sets (2 sides x 4 webYs at |X| = 3300, Z in [1430, 2115])
        if (IsMarkEnabled(cfg, "H6-1a") && cfg.H6_1a_Enabled)
        {
            double d = GetDiameter(cfg, "H6-1a", cfg.D19_mm);
            double mass = GetUnitMass(cfg, d);

            foreach (int side in new[] { -1, 1 })
            {
                string sideTag = side < 0 ? "NegX" : "PosX";
                double x = side * xEndTip;
                for (int w = 0; w < webYs.Count; w++)
                {
                    double wy = webYs[w];
                    int ySign = wy < 0 ? 1 : -1;
                    plan.Sets.Add(new PierheadRebarSetSpec
                    {
                        Mark = "H6-1a",
                        Role = $"H6-1a-{sideTag}-Web{w + 1}",
                        Diameter_mm = d,
                        UnitMassKgPerM = mass,
                        Kind = PierheadSetKind.Single,
                        Style = PierheadBarStyle.StirrupTie,
                        HookKind = PierheadHookKind.Stirrup135,
                        ArrayCount = 1,
                        ArrayLength_mm = 0.0,
                        NormalDir = new Point3Mm(1.0, 0.0, 0.0),
                        Curves = new List<PierheadBarCurve>
                        {
                            Curve(new Point3Mm(x, wy, zTipBot), new Point3Mm(x, wy, zTipTop))
                        },
                        InwardTarget0 = new Point3Mm(x, wy + ySign * 200.0, zTipBot),
                        InwardTarget1 = new Point3Mm(x, wy + ySign * 200.0, zTipTop),
                        PreferredHookYSign = ySign
                    });
                }
            }
        }

        // 18. H7: 2 uniform sets x 43 (Z = 2150 & 1620, Y in [-2162.5, +2162.5], X in [-3150, +3150])
        if (IsMarkEnabled(cfg, "H7") && cfg.H7_CountPerLayer > 0)
        {
            double d = GetDiameter(cfg, "H7", cfg.D19_mm);
            double mass = GetUnitMass(cfg, d);
            double minClr = cfg.Cover_mm + d * 0.5 + 1.0;
            List<double> layerZs = cfg.H7_LayerZs_mm.Count > 0
                ? cfg.H7_LayerZs_mm
                : new List<double> { 2150.0, 1620.0 };

            for (int l = 0; l < layerZs.Count; l++)
            {
                double z = layerZs[l];
                double yLayer = z < zLower
                    ? Math.Min(yTopBar, geom.LowerHalfWidthYAtZ(z) - minClr * secLy)
                    : yTopBar;
                double xMaxAtZ = z < zLower
                    ? geom.LowerHalfWidthXAtZ(z) - minClr * secLx
                    : geom.UpperHalfWidthXAtZ(z) - minClr * secUx;
                double xLayerEnd = Math.Min(xCantEnd, xMaxAtZ);
                double x0 = -xLayerEnd;
                double arrLen = 2.0 * xLayerEnd;

                plan.Sets.Add(new PierheadRebarSetSpec
                {
                    Mark = "H7",
                    Role = $"H7-Layer{l + 1}",
                    Diameter_mm = d,
                    UnitMassKgPerM = mass,
                    Kind = PierheadSetKind.Uniform,
                    Style = PierheadBarStyle.StirrupTie,
                    HookKind = PierheadHookKind.Stirrup135,
                    ArrayCount = cfg.H7_CountPerLayer,
                    ArrayLength_mm = arrLen,
                    NormalDir = new Point3Mm(1.0, 0.0, 0.0),
                    Curves = new List<PierheadBarCurve>
                    {
                        Curve(new Point3Mm(x0, -yLayer, z), new Point3Mm(x0, yLayer, z))
                    },
                    InwardTarget0 = new Point3Mm(x0, -yLayer, z - 200.0),
                    InwardTarget1 = new Point3Mm(x0, yLayer, z - 200.0)
                });
            }
        }

        FinalizePlan(plan, geom, cfg);
        return plan;
    }

    private static void ValidateInputs(PierheadGeometryInfo geom, PierheadRebarConfig cfg)
    {
        if (geom.TopWidthX_mm <= 0 || geom.MidWidthX_mm <= 0 || geom.BottomWidthX_mm <= 0)
            throw new ArgumentOutOfRangeException(nameof(geom), "Pierhead X widths must be positive.");
        if (geom.TopWidthY_mm <= 0 || geom.BottomWidthY_mm <= 0)
            throw new ArgumentOutOfRangeException(nameof(geom), "Pierhead Y widths must be positive.");
        if (geom.TotalHeight_mm <= 0 || geom.UpperBlockHeight_mm <= 0 || geom.LowerHaunchHeight_mm <= 0)
            throw new ArgumentOutOfRangeException(nameof(geom), "Pierhead heights must be positive.");
        if (cfg.Cover_mm < 0)
            throw new ArgumentOutOfRangeException(nameof(cfg), "Cover_mm cannot be negative.");
    }

    private static bool IsMarkEnabled(PierheadRebarConfig cfg, string mark)
    {
        return !cfg.MarkConfigs.TryGetValue(mark, out PierheadMarkConfig? mc) || mc.Enabled;
    }

    private static double GetDiameter(PierheadRebarConfig cfg, string mark, double fallback)
    {
        if (cfg.MarkConfigs.TryGetValue(mark, out PierheadMarkConfig? mc) && mc.Diameter_mm > 0)
            return mc.Diameter_mm;
        return fallback;
    }

    private static double GetUnitMass(PierheadRebarConfig cfg, double diameterMm)
    {
        return diameterMm >= 25.0 ? cfg.D32UnitMassKgPerM : cfg.D19UnitMassKgPerM;
    }

    private static double Interpolate(double start, double end, int index, int count)
    {
        if (count <= 1)
            return start;
        return start + (end - start) * index / (count - 1);
    }

    private static PierheadBarCurve Curve(params Point3Mm[] pts)
    {
        return new PierheadBarCurve { Points = new List<Point3Mm>(pts) };
    }

    private static void FinalizePlan(PierheadPlan plan, PierheadGeometryInfo geom, PierheadRebarConfig cfg)
    {
        int varyingSets = 0;
        int uniformSets = 0;
        int singleSets = 0;
        int totalBars = 0;
        double d19Kg = 0.0;
        double d32Kg = 0.0;
        double minCover = double.PositiveInfinity;
        int coverViolations = 0;

        var markBuckets = new Dictionary<string, (double Dia, int Sets, int Bars, double MinL, double MaxL, double Kg)>(
            StringComparer.OrdinalIgnoreCase);

        foreach (PierheadRebarSetSpec set in plan.Sets)
        {
            switch (set.Kind)
            {
                case PierheadSetKind.Varying:
                    varyingSets++;
                    break;
                case PierheadSetKind.Uniform:
                    uniformSets++;
                    break;
                case PierheadSetKind.Single:
                    singleSets++;
                    break;
            }

            int bars = set.Kind == PierheadSetKind.Varying
                ? set.Curves.Count
                : (set.Kind == PierheadSetKind.Single ? 1 : set.ArrayCount);

            totalBars += bars;

            double hookAllowanceMm = set.HookKind switch
            {
                PierheadHookKind.Stirrup135 => 2.0 * cfg.D19SeismicHookLength_mm,
                PierheadHookKind.Standard135 => 2.0 * (cfg.D32StandardHookLength_mm > 0.0
                    ? cfg.D32StandardHookLength_mm
                    : cfg.D32AutoHookAllowance_mm),
                _ => 0.0
            };

            double setMinL = double.PositiveInfinity;
            double setMaxL = 0.0;
            double setTotalLenMm = 0.0;

            if (set.Kind == PierheadSetKind.Uniform && set.Curves.Count > 0)
            {
                double len = set.Curves[0].TotalLengthMm() + hookAllowanceMm;
                setMinL = len;
                setMaxL = len;
                setTotalLenMm = len * bars;
            }
            else
            {
                foreach (PierheadBarCurve c in set.Curves)
                {
                    double len = c.TotalLengthMm() + hookAllowanceMm;
                    if (len < setMinL) setMinL = len;
                    if (len > setMaxL) setMaxL = len;
                    setTotalLenMm += len;
                }
            }

            if (double.IsPositiveInfinity(setMinL))
                setMinL = 0.0;

            double setKg = (setTotalLenMm / 1000.0) * set.UnitMassKgPerM;
            if (set.Diameter_mm >= 25.0)
                d32Kg += setKg;
            else
                d19Kg += setKg;

            if (markBuckets.TryGetValue(set.Mark, out var b))
            {
                markBuckets[set.Mark] = (
                    b.Dia,
                    b.Sets + 1,
                    b.Bars + bars,
                    Math.Min(b.MinL, setMinL),
                    Math.Max(b.MaxL, setMaxL),
                    b.Kg + setKg);
            }
            else
            {
                markBuckets[set.Mark] = (set.Diameter_mm, 1, bars, setMinL, setMaxL, setKg);
            }

            // Cover verification across all bars & curve vertices
            double barRadius = set.Diameter_mm * 0.5;
            if (set.Kind == PierheadSetKind.Uniform && set.Curves.Count > 0)
            {
                PierheadBarCurve baseCurve = set.Curves[0];
                int nArr = Math.Max(1, set.ArrayCount);
                for (int i = 0; i < nArr; i++)
                {
                    double offset = nArr > 1 ? set.ArrayLength_mm * i / (nArr - 1) : 0.0;
                    Point3Mm shift = set.NormalDir * offset;
                    foreach (Point3Mm p in baseCurve.Points)
                    {
                        Point3Mm q = p + shift;
                        double cov = geom.ClearCoverMm(q.X, q.Y, q.Z, barRadius);
                        if (cov < minCover) minCover = cov;
                        if (cov < cfg.Cover_mm - 0.5) coverViolations++;
                    }
                }
            }
            else
            {
                foreach (PierheadBarCurve c in set.Curves)
                {
                    foreach (Point3Mm p in c.Points)
                    {
                        double cov = geom.ClearCoverMm(p.X, p.Y, p.Z, barRadius);
                        if (cov < minCover) minCover = cov;
                        if (cov < cfg.Cover_mm - 0.5) coverViolations++;
                    }
                }
            }
        }

        plan.TotalSets = plan.Sets.Count;
        plan.VaryingSets = varyingSets;
        plan.UniformSets = uniformSets;
        plan.SingleSets = singleSets;
        plan.TotalBars = totalBars;
        plan.EstimatedD19Kg = d19Kg;
        plan.EstimatedD32Kg = d32Kg;
        plan.EstimatedTotalKg = d19Kg + d32Kg;
        plan.MinClearCoverMm = double.IsPositiveInfinity(minCover) ? 0.0 : minCover;
        plan.CoverViolationCount = coverViolations;

        if (coverViolations > 0)
        {
            plan.Warnings.Add(
                $"Detected {coverViolations} bar point(s) with clear cover < {cfg.Cover_mm:F1} mm (min = {plan.MinClearCoverMm:F1} mm).");
        }

        foreach (KeyValuePair<string, (double Dia, int Sets, int Bars, double MinL, double MaxL, double Kg)> kvp in markBuckets)
        {
            plan.MarkSummaries.Add(new PierheadMarkSummary
            {
                Mark = kvp.Key,
                Diameter_mm = kvp.Value.Dia,
                Sets = kvp.Value.Sets,
                Bars = kvp.Value.Bars,
                MinLengthMm = kvp.Value.MinL,
                MaxLengthMm = kvp.Value.MaxL,
                TotalKg = kvp.Value.Kg
            });
        }
    }
}
