using System.Globalization;
using System.Windows;
using System.Windows.Media;
using BoredpileRebarBuilder.Pierhead.Models;

namespace BoredpileRebarBuilder.Pierhead.UI;

public sealed class PierheadPreviewControl : FrameworkElement
{
    public static readonly DependencyProperty PlanProperty =
        DependencyProperty.Register(
            nameof(Plan),
            typeof(PierheadPlan),
            typeof(PierheadPreviewControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private static readonly Typeface UiTypeface = new("Segoe UI");
    private static readonly Typeface MonoTypeface = new("Consolas");

    private static readonly Brush BgBrush = Freeze(new SolidColorBrush(Color.FromRgb(15, 23, 42)));
    private static readonly Brush PanelBgBrush = Freeze(new SolidColorBrush(Color.FromRgb(20, 30, 50)));
    private static readonly Brush ConcreteBrush = Freeze(new SolidColorBrush(Color.FromRgb(30, 41, 59)));
    private static readonly Brush BadgeOkBgBrush = Freeze(new SolidColorBrush(Color.FromArgb(36, 52, 211, 153)));
    private static readonly Brush BadgeWarnBgBrush = Freeze(new SolidColorBrush(Color.FromArgb(40, 248, 113, 113)));

    private static readonly Brush TextPrimaryBrush = Freeze(new SolidColorBrush(Color.FromRgb(241, 245, 249)));
    private static readonly Brush TextMutedBrush = Freeze(new SolidColorBrush(Color.FromRgb(148, 163, 184)));

    private static readonly Brush RedBarBrush = Freeze(new SolidColorBrush(Color.FromRgb(248, 113, 113)));
    private static readonly Brush MagentaBarBrush = Freeze(new SolidColorBrush(Color.FromRgb(244, 114, 182)));
    private static readonly Brush CyanBarBrush = Freeze(new SolidColorBrush(Color.FromRgb(56, 189, 248)));
    private static readonly Brush EmeraldBrush = Freeze(new SolidColorBrush(Color.FromRgb(52, 211, 153)));
    private static readonly Brush AmberBarBrush = Freeze(new SolidColorBrush(Color.FromRgb(251, 191, 36)));

    private static readonly Pen BorderPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(51, 65, 85)), 1.0));
    private static readonly Pen ConcretePen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(100, 116, 139)), 1.4));
    private static readonly Pen DimPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(100, 116, 139)), 0.8));
    private static readonly Pen CenterLinePen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(130, 148, 163, 184)), 0.8)
    {
        DashStyle = new DashStyle(new double[] { 6, 3, 1.5, 3 }, 0)
    });
    private static readonly Pen HaunchLinePen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(100, 148, 163, 184)), 0.75)
    {
        DashStyle = new DashStyle(new double[] { 3, 3 }, 0)
    });

    private static readonly Pen RedPen = Freeze(new Pen(RedBarBrush, 1.8));
    private static readonly Pen MagentaPen = Freeze(new Pen(MagentaBarBrush, 1.4));
    private static readonly Pen MagentaSoftPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(145, 244, 114, 182)), 0.95));
    private static readonly Pen CyanPen = Freeze(new Pen(CyanBarBrush, 1.15));
    private static readonly Pen CyanSoftPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(170, 56, 189, 248)), 0.9));
    private static readonly Pen EmeraldPen = Freeze(new Pen(EmeraldBrush, 1.1));
    private static readonly Pen AmberPen = Freeze(new Pen(AmberBarBrush, 1.25));

    private static readonly (string Label, Brush Brush)[] LegendItems =
    {
        ("H2 D32", RedBarBrush),
        ("H1-2 / H3 Sengkang", MagentaBarBrush),
        ("H6 / H4a Web", CyanBarBrush),
        ("H4 Pinggang", EmeraldBrush),
        ("H5 / H1-1 / H7", AmberBarBrush)
    };

    public PierheadPlan? Plan
    {
        get => (PierheadPlan?)GetValue(PlanProperty);
        set => SetValue(PlanProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        double w = ActualWidth;
        double h = ActualHeight;
        if (w < 60 || h < 60) return;

        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        dc.DrawRoundedRectangle(BgBrush, BorderPen, new Rect(0, 0, w, h), 6, 6);

        PierheadPlan? plan = Plan;
        if (plan is null || plan.Host.MidWidthX_mm <= 0 || plan.Host.TopWidthY_mm <= 0 || plan.Host.TotalHeight_mm <= 0)
        {
            FormattedText empty = MakeText("Pratinjau pierhead tidak tersedia", 12, TextMutedBrush, dpi);
            dc.DrawText(empty, new Point((w - empty.Width) * 0.5, (h - empty.Height) * 0.5));
            return;
        }

        const double pad = 8;
        const double gap = 8;
        double innerW = Math.Max(140, w - pad * 2 - gap);
        double leftW = innerW * 0.58;
        double rightW = innerW - leftW;
        double panelH = Math.Max(100, h - pad * 2);

        var leftRect = new Rect(pad, pad, leftW, panelH);
        var rightRect = new Rect(pad + leftW + gap, pad, rightW, panelH);

        DrawSideElevationXZ(dc, leftRect, plan, dpi);
        DrawCrossSectionYZ(dc, rightRect, plan, dpi);
    }

    private static void DrawSideElevationXZ(DrawingContext dc, Rect rect, PierheadPlan plan, double dpi)
    {
        dc.DrawRoundedRectangle(PanelBgBrush, BorderPen, rect, 4, 4);
        dc.PushClip(new RectangleGeometry(rect));
        try
        {
            PierheadGeometryInfo host = plan.Host;
            FormattedText title = MakeText("TAMPAK SAMPING (X–Z)", 10.0, TextPrimaryBrush, dpi, bold: true);
            dc.DrawText(title, new Point(rect.Left + 8, rect.Top + 6));

            string summary = $"{plan.TotalSets} set / {plan.TotalBars.ToString("N0", IdCulture)} btg";
            FormattedText sumTxt = MakeText(summary, 8.6, EmeraldBrush, dpi, bold: true, mono: true);
            bool badgeInline = rect.Width - title.Width - 24 > sumTxt.Width + 10;
            if (badgeInline)
            {
                DrawBadge(dc, sumTxt, rect.Right - 8 - sumTxt.Width - 8, rect.Top + 5, isOk: true);
            }
            else
            {
                DrawBadge(dc, sumTxt, rect.Left + 8, rect.Top + 21, isOk: true);
            }

            double legendAvailW = Math.Max(60, rect.Width - 16);
            double legendH = MeasureLegendHeight(LegendItems, legendAvailW, dpi);

            double topMargin = badgeInline ? 38 : 50;
            double bottomMargin = 38 + legendH;
            double leftMargin = 54;
            double rightMargin = 46;

            double drawW = Math.Max(40, rect.Width - leftMargin - rightMargin);
            double drawH = Math.Max(40, rect.Height - topMargin - bottomMargin);

            double maxW = Math.Max(host.MidWidthX_mm, Math.Max(host.TopWidthX_mm, host.BottomWidthX_mm));
            double scale = Math.Min(drawW / maxW, drawH / host.TotalHeight_mm);

            double cx = rect.Left + leftMargin + drawW * 0.5;
            double botY = rect.Top + topMargin + (drawH + host.TotalHeight_mm * scale) * 0.5;

            Point ToXZ(double x, double z) => new(cx + x * scale, botY - z * scale);

            double hTop = host.TopWidthX_mm * 0.5;
            double hMid = host.MidWidthX_mm * 0.5;
            double hBot = host.BottomWidthX_mm * 0.5;
            double zLow = host.LowerHaunchHeight_mm;
            double zTot = host.TotalHeight_mm;

            // Concrete outline (tapered upper block + sloped haunch)
            DrawPolygon(dc, ConcreteBrush, ConcretePen, new[]
            {
                ToXZ(-hBot, 0),
                ToXZ(hBot, 0),
                ToXZ(hMid, zLow),
                ToXZ(hTop, zTot),
                ToXZ(-hTop, zTot),
                ToXZ(-hMid, zLow)
            });

            // Haunch transition dashed line (zLow) & Centerline (CL)
            dc.DrawLine(HaunchLinePen, ToXZ(-hMid, zLow), ToXZ(hMid, zLow));
            Point clTop = ToXZ(0, zTot);
            Point clBot = ToXZ(0, 0);
            dc.DrawLine(CenterLinePen, new Point(clTop.X, clTop.Y - 4), new Point(clBot.X, clBot.Y + 4));

            // 1. H1-2c (core), H1-2b (varying haunch), H1-2a (tip) vertical U-stirrup projections (soft magenta)
            foreach (PierheadRebarSetSpec set in plan.Sets)
            {
                if (set.Mark is not ("H1-2c" or "H1-2b" or "H1-2a") || set.Curves.Count == 0) continue;

                if (set.Kind == PierheadSetKind.Uniform)
                {
                    DrawUniformVerticalSpanXZ(dc, set, MagentaSoftPen, ToXZ);
                }
                else
                {
                    foreach (PierheadBarCurve curve in set.Curves)
                        DrawVerticalSpanXZ(dc, curve, MagentaSoftPen, ToXZ);
                }
            }

            // 2. H6-2 (core), H6-1 (varying haunch), H6-1a (tip) web vertical bars (cyan)
            // Only draw one web representative (Web1) in X-Z to avoid 4x overdraw
            bool hasWeb1H6 = plan.Sets.Any(s =>
                s.Mark is ("H6-1" or "H6-2" or "H6-1a") &&
                s.Role.EndsWith("-Web1", StringComparison.OrdinalIgnoreCase));

            foreach (PierheadRebarSetSpec set in plan.Sets)
            {
                if (set.Mark is not ("H6-1" or "H6-2" or "H6-1a") || set.Curves.Count == 0) continue;
                if (hasWeb1H6 && !set.Role.EndsWith("-Web1", StringComparison.OrdinalIgnoreCase)) continue;

                if (set.Kind == PierheadSetKind.Uniform)
                {
                    DrawUniformVerticalSpanXZ(dc, set, CyanPen, ToXZ);
                }
                else
                {
                    foreach (PierheadBarCurve curve in set.Curves)
                        DrawPolylineXZ(dc, curve, CyanPen, ToXZ);
                }
            }

            // 3. H4a-1 / H4a-2 horizontal web ties (soft cyan, Web1 representative)
            bool hasWeb1H4a = plan.Sets.Any(s =>
                s.Mark is ("H4a-1" or "H4a-2") &&
                s.Role.EndsWith("-Web1", StringComparison.OrdinalIgnoreCase));

            foreach (PierheadRebarSetSpec set in plan.Sets)
            {
                if (set.Mark is not ("H4a-1" or "H4a-2") || set.Curves.Count == 0) continue;
                if (hasWeb1H4a && !set.Role.EndsWith("-Web1", StringComparison.OrdinalIgnoreCase)) continue;

                foreach (PierheadBarCurve curve in set.Curves)
                    DrawPolylineXZ(dc, curve, CyanSoftPen, ToXZ);
            }

            // 4. H4-1 / H4-2 outer waist bars (emerald, one side representative in X-Z)
            foreach (PierheadRebarSetSpec set in plan.Sets)
            {
                if (set.Mark is not ("H4-1" or "H4-2") || set.Curves.Count == 0) continue;
                if (set.Role.EndsWith("-PosY", StringComparison.OrdinalIgnoreCase)) continue;

                foreach (PierheadBarCurve curve in set.Curves)
                    DrawPolylineXZ(dc, curve, EmeraldPen, ToXZ);
            }

            // 5. H5a / H5b end U-bars (amber)
            foreach (PierheadRebarSetSpec set in plan.Sets)
            {
                if (set.Mark is not ("H5a" or "H5b")) continue;
                foreach (PierheadBarCurve curve in set.Curves)
                    DrawPolylineXZ(dc, curve, AmberPen, ToXZ);
            }

            // 6. H1-1 / H1a top ties & H7 cross-ties as amber dots along X
            double tieDotR = Math.Clamp(scale * 16.0, 1.3, 2.2);
            foreach (PierheadRebarSetSpec set in plan.Sets)
            {
                if (set.Mark is not ("H1-1" or "H1a" or "H7") || set.Curves.Count == 0) continue;
                Point3Mm p0 = set.Curves[0].Points[0];
                int n = Math.Max(1, set.ArrayCount);
                double step = n > 1 ? set.ArrayLength_mm / (n - 1) : 0.0;
                int stride = Math.Max(1, n / 28);
                for (int i = 0; i < n; i += stride)
                {
                    double x = p0.X + set.NormalDir.X * (i * step);
                    dc.DrawEllipse(AmberBarBrush, null, ToXZ(x, p0.Z), tieDotR, tieDotR);
                }
            }

            // 7. H3 diagonal U-stirrup (magenta) + inward 135° hook ticks
            foreach (PierheadRebarSetSpec set in plan.Sets)
            {
                if (!set.Mark.Equals("H3", StringComparison.OrdinalIgnoreCase) || set.Curves.Count == 0) continue;
                PierheadBarCurve c = set.Curves[0];
                DrawPolylineXZ(dc, c, MagentaPen, ToXZ);
                if (c.Points.Count >= 2)
                {
                    Point pStart = ToXZ(c.Points[0].X, c.Points[0].Z);
                    Point pEnd = ToXZ(c.Points[^1].X, c.Points[^1].Z);
                    dc.DrawLine(MagentaPen, pStart, new Point(pStart.X + 4.0, pStart.Y + 4.0));
                    dc.DrawLine(MagentaPen, pEnd, new Point(pEnd.X - 4.0, pEnd.Y + 4.0));
                }
            }

            // 8. Top D32 H2-1 / H2-2 (red) + 135° hook ticks for H2-1
            foreach (PierheadRebarSetSpec set in plan.Sets)
            {
                if (set.Mark is not ("H2-1" or "H2-2") || set.Curves.Count == 0) continue;
                PierheadBarCurve c = set.Curves[0];
                DrawPolylineXZ(dc, c, RedPen, ToXZ);
                if (set.Mark.Equals("H2-1", StringComparison.OrdinalIgnoreCase) && c.Points.Count >= 2)
                {
                    Point pL = ToXZ(c.Points[0].X, c.Points[0].Z);
                    Point pR = ToXZ(c.Points[^1].X, c.Points[^1].Z);
                    dc.DrawLine(RedPen, pL, new Point(pL.X + 3.5, pL.Y + 4.5));
                    dc.DrawLine(RedPen, pR, new Point(pR.X - 3.5, pR.Y + 4.5));
                }
            }

            // Dimension annotations: TopX above, BotX + MidX below, UpperH/LowerH left, H right
            Point topL = ToXZ(-hTop, zTot);
            Point topR = ToXZ(hTop, zTot);
            DrawHorizontalDim(dc, topL, topR, -10, $"TopX={host.TopWidthX_mm.ToString("N0", IdCulture)}", dpi);

            Point botL = ToXZ(-hBot, 0);
            Point botR = ToXZ(hBot, 0);
            DrawHorizontalDim(dc, botL, botR, 10, $"BotX={host.BottomWidthX_mm.ToString("N0", IdCulture)}", dpi);

            Point midL = ToXZ(-hMid, zLow);
            Point midR = ToXZ(hMid, zLow);
            DrawHorizontalDimAtY(dc, midL, midR, botL.Y + 24, $"MidX={host.MidWidthX_mm.ToString("N0", IdCulture)}", dpi);

            // Left vertical breakdown: UpperH & LowerH
            double dimLeftX = midL.X - 8;
            DrawVerticalDim(dc, new Point(midL.X, topL.Y), new Point(midL.X, midL.Y), dimLeftX - midL.X,
                $"U={host.UpperBlockHeight_mm.ToString("N0", IdCulture)}", dpi, alignLeft: true);
            DrawVerticalDim(dc, new Point(midL.X, midL.Y), new Point(midL.X, botL.Y), dimLeftX - midL.X,
                $"L={host.LowerHaunchHeight_mm.ToString("N0", IdCulture)}", dpi, alignLeft: true);

            // Right vertical total height H
            double dimRightX = midR.X + 8;
            DrawVerticalDim(dc, new Point(midR.X, topR.Y), new Point(midR.X, botR.Y), dimRightX - midR.X,
                $"H={zTot.ToString("N0", IdCulture)}", dpi, alignLeft: false);

            // Wrapping multi-row legend in footer
            DrawWrappingLegend(dc, rect.Left + 8, rect.Right - 8, rect.Bottom - legendH - 4, LegendItems, dpi);
        }
        finally
        {
            dc.Pop();
        }
    }

    private static void DrawCrossSectionYZ(DrawingContext dc, Rect rect, PierheadPlan plan, double dpi)
    {
        dc.DrawRoundedRectangle(PanelBgBrush, BorderPen, rect, 4, 4);
        dc.PushClip(new RectangleGeometry(rect));
        try
        {
            PierheadGeometryInfo host = plan.Host;
            FormattedText title = MakeText("POTONGAN MELINTANG (Y–Z)", 10.0, TextPrimaryBrush, dpi, bold: true);
            dc.DrawText(title, new Point(rect.Left + 8, rect.Top + 6));

            bool coverOk = plan.CoverViolationCount == 0;
            string coverText = coverOk
                ? $"Cover ≥ {plan.MinClearCoverMm.ToString("F1", IdCulture)} mm"
                : $"Cover {plan.MinClearCoverMm.ToString("F1", IdCulture)} mm!";
            FormattedText coverTxt = MakeText(coverText, 8.2, coverOk ? EmeraldBrush : RedBarBrush, dpi, bold: true, mono: true);
            bool badgeInline = rect.Width - title.Width - 22 > coverTxt.Width + 10;
            if (badgeInline)
            {
                DrawBadge(dc, coverTxt, rect.Right - 8 - coverTxt.Width - 8, rect.Top + 5, coverOk);
            }
            else
            {
                DrawBadge(dc, coverTxt, rect.Left + 8, rect.Top + 21, coverOk);
            }

            double topMargin = badgeInline ? 38 : 50;
            double bottomMargin = 38;
            double leftMargin = 46;
            double rightMargin = 16;

            double drawW = Math.Max(40, rect.Width - leftMargin - rightMargin);
            double drawH = Math.Max(40, rect.Height - topMargin - bottomMargin);

            double maxY = Math.Max(host.TopWidthY_mm, host.BottomWidthY_mm);
            double scale = Math.Min(drawW / maxY, drawH / host.TotalHeight_mm);

            double cx = rect.Left + leftMargin + drawW * 0.5;
            double botY = rect.Top + topMargin + (drawH + host.TotalHeight_mm * scale) * 0.5;

            Point ToYZ(double y, double z) => new(cx + y * scale, botY - z * scale);

            double hTopY = host.TopWidthY_mm * 0.5;
            double hBotY = host.BottomWidthY_mm * 0.5;
            double zLow = host.LowerHaunchHeight_mm;
            double zTot = host.TotalHeight_mm;

            // Flared Y concrete outline
            DrawPolygon(dc, ConcreteBrush, ConcretePen, new[]
            {
                ToYZ(-hBotY, 0),
                ToYZ(hBotY, 0),
                ToYZ(hTopY, zLow),
                ToYZ(hTopY, zTot),
                ToYZ(-hTopY, zTot),
                ToYZ(-hTopY, zLow)
            });

            // Haunch transition line & CL
            dc.DrawLine(HaunchLinePen, ToYZ(-hTopY, zLow), ToYZ(hTopY, zLow));
            Point clTop = ToYZ(0, zTot);
            Point clBot = ToYZ(0, 0);
            dc.DrawLine(CenterLinePen, new Point(clTop.X, clTop.Y - 4), new Point(clBot.X, clBot.Y + 4));

            // 1. H1-2b (representative haunch envelope) & H1-2a (tip) U-stirrups (soft magenta)
            foreach (PierheadRebarSetSpec set in plan.Sets)
            {
                if (set.Mark is not ("H1-2b" or "H1-2a") || set.Curves.Count == 0) continue;
                if (set.Role.EndsWith("-PosX", StringComparison.OrdinalIgnoreCase)) continue;

                if (set.Mark.Equals("H1-2b", StringComparison.OrdinalIgnoreCase))
                {
                    DrawPolylineYZ(dc, set.Curves[0], MagentaSoftPen, ToYZ);
                    if (set.Curves.Count > 1)
                        DrawPolylineYZ(dc, set.Curves[^1], MagentaSoftPen, ToYZ);
                }
                else
                {
                    DrawPolylineYZ(dc, set.Curves[0], MagentaSoftPen, ToYZ);
                }
            }

            // 2. H1-2c primary U-stirrup (magenta)
            foreach (PierheadRebarSetSpec set in plan.Sets)
            {
                if (!set.Mark.Equals("H1-2c", StringComparison.OrdinalIgnoreCase) || set.Curves.Count == 0) continue;
                DrawPolylineYZ(dc, set.Curves[0], MagentaPen, ToYZ);
            }

            // 3. 4 interior H6-2 webs (or H6-1 / H6-1a fallback if H6-2 disabled)
            bool hasH6_2 = plan.Sets.Any(s => s.Mark.Equals("H6-2", StringComparison.OrdinalIgnoreCase) && s.Curves.Count > 0);
            foreach (PierheadRebarSetSpec set in plan.Sets)
            {
                bool match = hasH6_2
                    ? set.Mark.Equals("H6-2", StringComparison.OrdinalIgnoreCase)
                    : set.Mark is ("H6-1" or "H6-1a") && !set.Role.Contains("-PosX-", StringComparison.OrdinalIgnoreCase);
                if (!match || set.Curves.Count == 0) continue;

                DrawPolylineYZ(dc, set.Curves[0], CyanPen, ToYZ);
            }

            // 4. H4a-1 / H4a-2 dots along the 4 interior webs
            double webDotR = Math.Clamp(scale * 18.0, 1.4, 2.4);
            foreach (PierheadRebarSetSpec set in plan.Sets)
            {
                if (set.Mark is not ("H4a-1" or "H4a-2") || set.Curves.Count == 0) continue;
                foreach (PierheadBarCurve curve in set.Curves)
                {
                    if (curve.Points.Count == 0) continue;
                    Point3Mm p0 = curve.Points[0];
                    dc.DrawEllipse(CyanBarBrush, null, ToYZ(p0.Y, p0.Z), webDotR, webDotR);
                }
            }

            // 5. H4-1 / H4-2 outer side waist dots (emerald)
            foreach (PierheadRebarSetSpec set in plan.Sets)
            {
                if (set.Mark is not ("H4-1" or "H4-2") || set.Curves.Count == 0) continue;
                foreach (PierheadBarCurve curve in set.Curves)
                {
                    if (curve.Points.Count == 0) continue;
                    Point3Mm p0 = curve.Points[0];
                    dc.DrawEllipse(EmeraldBrush, null, ToYZ(p0.Y, p0.Z), webDotR, webDotR);
                }
            }

            // 6. H1-1 (or H1a fallback) & H7 two-layer horizontal ties (amber)
            bool hasH1_1 = plan.Sets.Any(s => s.Mark.Equals("H1-1", StringComparison.OrdinalIgnoreCase) && s.Curves.Count > 0);
            foreach (PierheadRebarSetSpec set in plan.Sets)
            {
                bool isTopTie = hasH1_1
                    ? set.Mark.Equals("H1-1", StringComparison.OrdinalIgnoreCase)
                    : set.Mark.Equals("H1a", StringComparison.OrdinalIgnoreCase);
                if (!isTopTie && !set.Mark.Equals("H7", StringComparison.OrdinalIgnoreCase)) continue;
                if (set.Curves.Count == 0) continue;

                DrawPolylineYZ(dc, set.Curves[0], AmberPen, ToYZ);
            }

            // 7. H2-1 / H2-2 top D32 dots (red)
            double dotR = Math.Clamp(scale * 24.0, 1.8, 3.0);
            foreach (PierheadRebarSetSpec set in plan.Sets)
            {
                if (set.Mark is not ("H2-1" or "H2-2") || set.Curves.Count == 0) continue;
                Point3Mm p0 = set.Curves[0].Points[0];
                int n = Math.Max(1, set.ArrayCount);
                double step = n > 1 ? set.ArrayLength_mm / (n - 1) : 0.0;
                for (int i = 0; i < n; i++)
                {
                    double y = p0.Y + set.NormalDir.Y * (i * step);
                    dc.DrawEllipse(RedBarBrush, null, ToYZ(y, p0.Z), dotR, dotR);
                }
            }

            // Dimension annotations: TopY, BotY, H
            Point topL = ToYZ(-hTopY, zTot);
            Point topR = ToYZ(hTopY, zTot);
            DrawHorizontalDim(dc, topL, topR, -10, $"TopY={host.TopWidthY_mm.ToString("N0", IdCulture)}", dpi);

            Point botL = ToYZ(-hBotY, 0);
            Point botR = ToYZ(hBotY, 0);
            DrawHorizontalDim(dc, botL, botR, 10, $"BotY={host.BottomWidthY_mm.ToString("N0", IdCulture)}", dpi);

            DrawVerticalDim(dc, topL, new Point(topL.X, botL.Y), -8,
                $"H={zTot.ToString("N0", IdCulture)}", dpi, alignLeft: true);

            // Compact footer note
            string footer = $"4 Web • {plan.VaryingSets}V / {plan.UniformSets}U / {plan.SingleSets}S";
            FormattedText footTxt = MakeText(footer, 8.0, TextMutedBrush, dpi, mono: true);
            dc.DrawText(footTxt, new Point(rect.Left + 8, rect.Bottom - footTxt.Height - 5));
        }
        finally
        {
            dc.Pop();
        }
    }

    private static void DrawUniformVerticalSpanXZ(
        DrawingContext dc,
        PierheadRebarSetSpec set,
        Pen pen,
        Func<double, double, Point> toXZ)
    {
        PierheadBarCurve curve = set.Curves[0];
        if (curve.Points.Count < 2) return;

        double zMin = curve.Points.Min(p => p.Z);
        double zMax = curve.Points.Max(p => p.Z);
        double x0 = curve.Points[0].X;

        int n = Math.Max(1, set.ArrayCount);
        double step = n > 1 ? set.ArrayLength_mm / (n - 1) : 0.0;
        for (int i = 0; i < n; i++)
        {
            double x = x0 + set.NormalDir.X * (i * step);
            dc.DrawLine(pen, toXZ(x, zMin), toXZ(x, zMax));
        }
    }

    private static void DrawVerticalSpanXZ(
        DrawingContext dc,
        PierheadBarCurve curve,
        Pen pen,
        Func<double, double, Point> toXZ)
    {
        if (curve.Points.Count < 2) return;
        double zMin = curve.Points.Min(p => p.Z);
        double zMax = curve.Points.Max(p => p.Z);
        double x = curve.Points[0].X;
        dc.DrawLine(pen, toXZ(x, zMin), toXZ(x, zMax));
    }

    private static void DrawPolygon(DrawingContext dc, Brush fill, Pen stroke, Point[] pts)
    {
        if (pts.Length < 3) return;
        var geo = new StreamGeometry();
        using (StreamGeometryContext ctx = geo.Open())
        {
            ctx.BeginFigure(pts[0], isFilled: true, isClosed: true);
            for (int i = 1; i < pts.Length; i++)
                ctx.LineTo(pts[i], isStroked: true, isSmoothJoin: true);
        }
        geo.Freeze();
        dc.DrawGeometry(fill, stroke, geo);
    }

    private static void DrawPolylineXZ(DrawingContext dc, PierheadBarCurve curve, Pen pen, Func<double, double, Point> toXZ)
    {
        if (curve.Points.Count < 2) return;
        var geo = new StreamGeometry();
        using (StreamGeometryContext ctx = geo.Open())
        {
            ctx.BeginFigure(toXZ(curve.Points[0].X, curve.Points[0].Z), isFilled: false, isClosed: false);
            for (int i = 1; i < curve.Points.Count; i++)
                ctx.LineTo(toXZ(curve.Points[i].X, curve.Points[i].Z), isStroked: true, isSmoothJoin: true);
        }
        geo.Freeze();
        dc.DrawGeometry(null, pen, geo);
    }

    private static void DrawPolylineYZ(DrawingContext dc, PierheadBarCurve curve, Pen pen, Func<double, double, Point> toYZ)
    {
        if (curve.Points.Count < 2) return;
        var geo = new StreamGeometry();
        using (StreamGeometryContext ctx = geo.Open())
        {
            ctx.BeginFigure(toYZ(curve.Points[0].Y, curve.Points[0].Z), isFilled: false, isClosed: false);
            for (int i = 1; i < curve.Points.Count; i++)
                ctx.LineTo(toYZ(curve.Points[i].Y, curve.Points[i].Z), isStroked: true, isSmoothJoin: true);
        }
        geo.Freeze();
        dc.DrawGeometry(null, pen, geo);
    }

    private static void DrawHorizontalDim(DrawingContext dc, Point left, Point right, double offsetY, string label, double dpi)
    {
        DrawHorizontalDimAtY(dc, left, right, left.Y + offsetY, label, dpi, above: offsetY < 0);
    }

    private static void DrawHorizontalDimAtY(
        DrawingContext dc,
        Point left,
        Point right,
        double y,
        string label,
        double dpi,
        bool above = false)
    {
        dc.DrawLine(DimPen, new Point(left.X, left.Y), new Point(left.X, y));
        dc.DrawLine(DimPen, new Point(right.X, right.Y), new Point(right.X, y));
        dc.DrawLine(DimPen, new Point(left.X, y), new Point(right.X, y));

        FormattedText txt = MakeText(label, 8.0, TextMutedBrush, dpi, mono: true);
        double midX = (left.X + right.X) * 0.5 - txt.Width * 0.5;
        double textY = above ? y - txt.Height - 1 : y + 1;
        dc.DrawText(txt, new Point(midX, textY));
    }

    private static void DrawVerticalDim(
        DrawingContext dc,
        Point top,
        Point bottom,
        double offsetX,
        string label,
        double dpi,
        bool alignLeft)
    {
        double x = top.X + offsetX;
        dc.DrawLine(DimPen, top, new Point(x, top.Y));
        dc.DrawLine(DimPen, bottom, new Point(x, bottom.Y));
        dc.DrawLine(DimPen, new Point(x, top.Y), new Point(x, bottom.Y));

        FormattedText txt = MakeText(label, 7.8, TextMutedBrush, dpi, mono: true);
        double textX = alignLeft ? x - txt.Width - 3 : x + 3;
        double textY = (top.Y + bottom.Y) * 0.5 - txt.Height * 0.5;
        dc.DrawText(txt, new Point(textX, textY));
    }

    private static void DrawBadge(DrawingContext dc, FormattedText txt, double x, double y, bool isOk)
    {
        var badgeRect = new Rect(x, y, txt.Width + 8, txt.Height + 2);
        dc.DrawRoundedRectangle(isOk ? BadgeOkBgBrush : BadgeWarnBgBrush, null, badgeRect, 3, 3);
        dc.DrawText(txt, new Point(x + 4, y + 1));
    }

    private static double MeasureLegendHeight((string Label, Brush Brush)[] items, double maxWidth, double dpi)
    {
        const double rowH = 13.0;
        double x = 0;
        int rows = 1;
        foreach ((string label, _) in items)
        {
            FormattedText txt = MakeText(label, 7.8, TextMutedBrush, dpi);
            double itemW = 10 + txt.Width + 9;
            if (x > 0 && x + itemW > maxWidth)
            {
                rows++;
                x = 0;
            }
            x += itemW;
        }
        return rows * rowH;
    }

    private static void DrawWrappingLegend(
        DrawingContext dc,
        double startX,
        double maxRight,
        double startY,
        (string Label, Brush Brush)[] items,
        double dpi)
    {
        const double rowH = 13.0;
        double x = startX;
        double y = startY;
        foreach ((string label, Brush brush) in items)
        {
            FormattedText txt = MakeText(label, 7.8, TextMutedBrush, dpi);
            double itemW = 10 + txt.Width + 9;
            if (x > startX && x + itemW > maxRight)
            {
                x = startX;
                y += rowH;
            }
            dc.DrawRectangle(brush, null, new Rect(x, y + 2.5, 6.5, 6.5));
            dc.DrawText(txt, new Point(x + 9, y));
            x += itemW;
        }
    }

    private static FormattedText MakeText(
        string text,
        double size,
        Brush brush,
        double dpi,
        bool bold = false,
        bool mono = false)
    {
        Typeface tf = mono ? MonoTypeface : UiTypeface;
        FontWeight weight = bold ? FontWeights.SemiBold : FontWeights.Normal;
        return new FormattedText(
            text,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            new Typeface(tf.FontFamily, FontStyles.Normal, weight, FontStretches.Normal),
            size,
            brush,
            dpi);
    }

    private static T Freeze<T>(T freezable) where T : Freezable
    {
        if (freezable.CanFreeze && !freezable.IsFrozen)
            freezable.Freeze();
        return freezable;
    }
}
