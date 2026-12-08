using System.Globalization;
using System.Windows;
using System.Windows.Media;
using BoredpileRebarBuilder.Models;

namespace BoredpileRebarBuilder.UI;

public sealed class CagePreviewControl : FrameworkElement
{
    public static readonly DependencyProperty PlanProperty =
        DependencyProperty.Register(
            nameof(Plan),
            typeof(CagePlan),
            typeof(CagePreviewControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly Typeface UiTypeface = new("Segoe UI");
    private static readonly Typeface MonoTypeface = new("Consolas");

    private static readonly Brush BgBrush = Freeze(new SolidColorBrush(Color.FromRgb(15, 23, 42)));
    private static readonly Brush PanelBgBrush = Freeze(new SolidColorBrush(Color.FromRgb(20, 30, 50)));
    private static readonly Brush ConcreteBrush = Freeze(new SolidColorBrush(Color.FromRgb(30, 41, 59)));
    private static readonly Brush ProtrusionBrush = Freeze(new SolidColorBrush(Color.FromArgb(40, 56, 189, 248)));
    private static readonly Brush TextPrimaryBrush = Freeze(new SolidColorBrush(Color.FromRgb(241, 245, 249)));
    private static readonly Brush TextMutedBrush = Freeze(new SolidColorBrush(Color.FromRgb(148, 163, 184)));
    private static readonly Brush MainBarBrush = Freeze(new SolidColorBrush(Color.FromRgb(96, 165, 250)));
    private static readonly Brush BottomBarBrush = Freeze(new SolidColorBrush(Color.FromRgb(52, 211, 153)));
    private static readonly Brush PdaExtraBarBrush = Freeze(new SolidColorBrush(Color.FromRgb(232, 121, 249)));
    private static readonly Brush DowelBrush = Freeze(new SolidColorBrush(Color.FromRgb(245, 158, 11)));
    private static readonly Brush PdaMeshBrush = Freeze(new SolidColorBrush(Color.FromRgb(163, 230, 53)));

    private static readonly Pen BorderPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(51, 65, 85)), 1.0));
    private static readonly Pen ConcretePen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(100, 116, 139)), 1.4));
    private static readonly Pen CoverPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(148, 163, 184)), 1.0)
    {
        DashStyle = new DashStyle(new double[] { 4, 3 }, 0)
    });
    private static readonly Pen SpiralOutlinePen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(56, 189, 248)), 1.2));
    private static readonly Pen ProtrusionPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(56, 189, 248)), 1.0)
    {
        DashStyle = new DashStyle(new double[] { 3, 3 }, 0)
    });
    private static readonly Pen MainBarLinePen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(96, 165, 250)), 1.3));
    private static readonly Pen BottomBarLinePen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(52, 211, 153)), 1.3));
    private static readonly Pen PdaExtraBarLinePen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(232, 121, 249)), 1.5));
    private static readonly Pen PdaHeadSpiralPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(192, 132, 252)), 1.35));
    private static readonly Pen PdaMeshPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(163, 230, 53)), 1.2));
    private static readonly Pen DowelPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(245, 158, 11)), 1.8));
    private static readonly Pen SpliceSpiralPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(249, 115, 22)), 1.5));
    private static readonly Pen StiffenerPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(192, 132, 252)), 1.1)
    {
        DashStyle = new DashStyle(new double[] { 3, 2 }, 0)
    });
    private static readonly Pen TickPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(100, 116, 139)), 1.0));

    private static readonly Color[] SpiralZoneColors =
    {
        Color.FromRgb(239, 68, 68),   // B2: Crimson
        Color.FromRgb(59, 130, 246),  // B2a: Blue
        Color.FromRgb(20, 184, 166),  // B2b: Teal
        Color.FromRgb(168, 85, 247)   // Extra: Purple
    };

    public CagePlan? Plan
    {
        get => (CagePlan?)GetValue(PlanProperty);
        set => SetValue(PlanProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        double w = ActualWidth;
        double h = ActualHeight;
        if (w < 40 || h < 40) return;

        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        dc.DrawRoundedRectangle(BgBrush, BorderPen, new Rect(0, 0, w, h), 6, 6);

        var plan = Plan;
        if (plan is null || plan.Pile.Diameter_mm <= 0)
        {
            var emptyText = MakeText("Preview tidak tersedia", 12, TextMutedBrush, dpi);
            dc.DrawText(emptyText, new Point((w - emptyText.Width) * 0.5, (h - emptyText.Height) * 0.5));
            return;
        }

        const double pad = 10;
        const double gap = 10;
        double leftW = Math.Max(120, (w - pad * 2 - gap) * 0.47);
        double rightW = Math.Max(120, w - pad * 2 - gap - leftW);
        double panelH = Math.Max(100, h - pad * 2);

        var leftRect = new Rect(pad, pad, leftW, panelH);
        var rightRect = new Rect(pad + leftW + gap, pad, rightW, panelH);

        DrawCrossSectionPanel(dc, leftRect, plan, dpi);
        DrawElevationPanel(dc, rightRect, plan, dpi);
    }

    private static void DrawCrossSectionPanel(DrawingContext dc, Rect rect, CagePlan plan, double dpi)
    {
        dc.DrawRoundedRectangle(PanelBgBrush, BorderPen, rect, 4, 4);

        var title = MakeText("DENAH (POTONGAN MELINTANG)", 10.5, TextPrimaryBrush, dpi, bold: true);
        dc.DrawText(title, new Point(rect.Left + 8, rect.Top + 6));

        double topMargin = 26;
        double bottomMargin = 46;
        double availW = Math.Max(40, rect.Width - 24);
        double availH = Math.Max(40, rect.Height - topMargin - bottomMargin);

        double pileRadiusMm = plan.Pile.Diameter_mm * 0.5;
        double scale = Math.Min(availW, availH) * 0.5 / Math.Max(1.0, pileRadiusMm);

        double cx = rect.Left + rect.Width * 0.5;
        double cy = rect.Top + topMargin + availH * 0.5;
        var center = new Point(cx, cy);

        // Concrete pile circle
        double rConcretePx = pileRadiusMm * scale;
        dc.DrawEllipse(ConcreteBrush, ConcretePen, center, rConcretePx, rConcretePx);

        // Cover circle (dashed)
        double rCoverMm = Math.Max(10, pileRadiusMm - plan.EffectiveCoverSide_mm);
        double rCoverPx = rCoverMm * scale;
        dc.DrawEllipse(null, CoverPen, center, rCoverPx, rCoverPx);

        // Outer spiral circle
        double rSpiralMm = plan.Summary.SpiralOuterRadius_mm > 0 ? plan.Summary.SpiralOuterRadius_mm : rCoverMm;
        double rSpiralPx = rSpiralMm * scale;
        dc.DrawEllipse(null, SpiralOutlinePen, center, rSpiralPx, rSpiralPx);

        // PDA Test 2-way top head mesh (B6)
        foreach (var mesh in plan.HeadMeshBars)
        {
            double x0 = cx + (mesh.StartX_mm - plan.Pile.CenterX_mm) * scale;
            double y0 = cy - (mesh.StartY_mm - plan.Pile.CenterY_mm) * scale;
            double x1 = cx + (mesh.EndX_mm - plan.Pile.CenterX_mm) * scale;
            double y1 = cy - (mesh.EndY_mm - plan.Pile.CenterY_mm) * scale;
            dc.DrawLine(PdaMeshPen, new Point(x0, y0), new Point(x1, y1));
        }

        // Main bars (convert world XY to pile-local XY and deduplicate overlapping positions)
        double barRadiusPx = Math.Clamp(16.0 * scale, 2.2, 4.8);
        var drawnPoints = new HashSet<(int, int)>();
        foreach (var bar in plan.MainBars)
        {
            double lx = bar.X_mm - plan.Pile.CenterX_mm;
            double ly = bar.Y_mm - plan.Pile.CenterY_mm;
            var key = ((int)Math.Round(lx), (int)Math.Round(ly));
            if (!drawnPoints.Add(key)) continue;

            double px = cx + lx * scale;
            double py = cy - ly * scale;
            var brush = bar.SegmentIndex == 99
                ? PdaExtraBarBrush
                : bar.BarTypeName.Equals("B1a", StringComparison.OrdinalIgnoreCase)
                    ? BottomBarBrush
                    : MainBarBrush;
            dc.DrawEllipse(brush, null, new Point(px, py), barRadiusPx, barRadiusPx);
        }

        // Top dowels (B5) with radial hook indicator
        double dowelRadiusPx = Math.Clamp(10.0 * scale, 2.2, 4.2);
        foreach (var dowel in plan.TopDowels)
        {
            double lx = dowel.X_mm - plan.Pile.CenterX_mm;
            double ly = dowel.Y_mm - plan.Pile.CenterY_mm;
            double px = cx + lx * scale;
            double py = cy - ly * scale;
            var pt = new Point(px, py);
            dc.DrawEllipse(DowelBrush, null, pt, dowelRadiusPx, dowelRadiusPx);

            double angleRad = dowel.Angle_deg * Math.PI / 180.0;
            double dir = dowel.HookPointsInward ? -1.0 : 1.0;
            double hookLen = Math.Clamp(10.0, 6.0, rConcretePx * 0.18);
            var hookEnd = new Point(
                px + dir * Math.Cos(angleRad) * hookLen,
                py - dir * Math.Sin(angleRad) * hookLen);
            dc.DrawLine(DowelPen, pt, hookEnd);
        }

        // Annotations at bottom
        int ringCount = plan.MainBars.Where(b => b.SegmentIndex != 99).Select(b => b.RingIndex).Distinct().Count();
        bool hasPda = plan.HeadMeshBars.Count > 0 || plan.PdaHeadStiffenerRing is not null || plan.MainBars.Any(b => b.SegmentIndex == 99);
        string info1 = $"D = {plan.Pile.Diameter_mm:N0} mm  |  Selimut = {plan.EffectiveCoverSide_mm:N0} mm";
        string info2 = hasPda
            ? $"Utama: {ringCount} | B5: {plan.TopDowels.Count} | PDA B6: {plan.HeadMeshBars.Count}"
            : $"Utama: {ringCount} btg  |  Dowel B5: {plan.TopDowels.Count} btg";

        dc.DrawText(MakeText(info1, 9.5, TextMutedBrush, dpi, mono: true), new Point(rect.Left + 8, rect.Bottom - 36));
        dc.DrawText(MakeText(info2, 9.5, hasPda ? PdaMeshBrush : DowelBrush, dpi, mono: true), new Point(rect.Left + 8, rect.Bottom - 20));
    }

    private static void DrawElevationPanel(DrawingContext dc, Rect rect, CagePlan plan, double dpi)
    {
        dc.DrawRoundedRectangle(PanelBgBrush, BorderPen, rect, 4, 4);

        var title = MakeText("POTONGAN ELEVASI (MEMANJANG)", 10.5, TextPrimaryBrush, dpi, bold: true);
        dc.DrawText(title, new Point(rect.Left + 8, rect.Top + 6));

        double zBot = plan.Pile.ZBot_mm;
        double zTop = plan.Pile.ZTop_mm;
        double zMax = zTop;
        foreach (var b in plan.MainBars)
            if (b.ZEnd_mm > zMax) zMax = b.ZEnd_mm;
        foreach (var d in plan.TopDowels)
            if (d.ZEnd_mm > zMax) zMax = d.ZEnd_mm;
        foreach (var sp in plan.Spirals)
            if (sp.ZEnd_mm > zMax) zMax = sp.ZEnd_mm;
        foreach (var m in plan.HeadMeshBars)
            if (m.Z_mm > zMax) zMax = m.Z_mm;

        double zSpan = Math.Max(1000.0, zMax - zBot);

        double topMargin = 32;
        double bottomMargin = 24;
        double drawH = Math.Max(60, rect.Height - topMargin - bottomMargin);
        double zToY(double z) => rect.Top + topMargin + (zMax - z) / zSpan * drawH;

        double pileScreenW = Math.Clamp(rect.Width * 0.38, 64, 140);
        double pileLeft = rect.Left + rect.Width * 0.5 - pileScreenW * 0.5;
        double pileRight = pileLeft + pileScreenW;

        double yTop = zToY(zTop);
        double yBot = zToY(zBot);
        double yMax = zToY(zMax);

        // Protrusion zone above ZTop
        if (zMax > zTop + 1.0)
        {
            var protRect = new Rect(pileLeft, yMax, pileScreenW, Math.Max(2, yTop - yMax));
            dc.DrawRectangle(ProtrusionBrush, ProtrusionPen, protRect);
        }

        // Concrete pile body
        var pileRect = new Rect(pileLeft, yTop, pileScreenW, Math.Max(4, yBot - yTop));
        dc.DrawRectangle(ConcreteBrush, ConcretePen, pileRect);

        double pileRadiusMm = Math.Max(1.0, plan.Pile.Diameter_mm * 0.5);
        double xScale = (pileScreenW * 0.5) / pileRadiusMm;
        double pileMidX = (pileLeft + pileRight) * 0.5;

        double cageHalfW = (plan.Summary.SpiralOuterRadius_mm > 0
            ? plan.Summary.SpiralOuterRadius_mm
            : pileRadiusMm - plan.EffectiveCoverSide_mm) * xScale;
        double cageLeft = pileMidX - cageHalfW;
        double cageRight = pileMidX + cageHalfW;

        // Main spiral zones
        var mainSpirals = plan.Spirals.Where(s => s.Role == "MainSpiral").ToList();
        for (int i = 0; i < mainSpirals.Count; i++)
        {
            var sp = mainSpirals[i];
            var color = SpiralZoneColors[Math.Min(i, SpiralZoneColors.Length - 1)];
            var pen = Freeze(new Pen(new SolidColorBrush(color), 1.15));

            double yStart = zToY(sp.ZEnd_mm);
            double yEnd = zToY(sp.ZStart_mm);
            double zoneH = Math.Max(2, yEnd - yStart);

            // Representative pitch spacing in pixels (clamped for visual clarity)
            double stepPx = Math.Clamp(sp.Pitch_mm / 35.0, 3.5, 11.0);
            for (double y = yStart; y <= yEnd; y += stepPx)
            {
                double nextY = Math.Min(yEnd, y + stepPx * 0.5);
                dc.DrawLine(pen, new Point(cageLeft, y), new Point(cageRight, nextY));
            }

            // Zone pitch label on the right
            if (zoneH >= 12)
            {
                string lbl = $"{sp.BarTypeName} @{sp.Pitch_mm:N0}";
                var txt = MakeText(lbl, 9.0, Freeze(new SolidColorBrush(color)), dpi, mono: true);
                dc.DrawText(txt, new Point(pileRight + 6, yStart + zoneH * 0.5 - txt.Height * 0.5));
            }
        }

        // Splice spirals (B2d) & PDA head spiral (B2c)
        foreach (var sp in plan.Spirals.Where(s => s.Role == "SpliceSpiral"))
        {
            double yStart = zToY(sp.ZEnd_mm);
            double yEnd = zToY(sp.ZStart_mm);
            double stepPx = 3.5;
            for (double y = yStart; y <= yEnd; y += stepPx)
                dc.DrawLine(SpliceSpiralPen, new Point(cageLeft - 2, y), new Point(cageRight + 2, y));
        }

        foreach (var sp in plan.Spirals.Where(s => s.Role == "PdaHeadSpiral"))
        {
            double yStart = zToY(sp.ZEnd_mm);
            double yEnd = zToY(sp.ZStart_mm);
            double stepPx = 4.5;
            for (double y = yStart; y <= yEnd; y += stepPx)
                dc.DrawLine(PdaHeadSpiralPen, new Point(cageLeft - 3, y), new Point(cageRight + 3, y));

            string lbl = $"{sp.BarTypeName} @{sp.Pitch_mm:N0}";
            var txt = MakeText(lbl, 8.8, PdaExtraBarBrush, dpi, mono: true);
            dc.DrawText(txt, new Point(pileRight + 6, yStart - 2));
        }

        // Stiffener rings (B3 main + PDA head tight rings)
        if (plan.StiffenerRing is { } ring && ring.Spacing_mm > 0)
        {
            double z = ring.ZStart_mm;
            int guard = 0;
            while (z <= ring.ZEnd_mm + 0.5 && guard++ < 200)
            {
                double y = zToY(z);
                dc.DrawLine(StiffenerPen, new Point(cageLeft, y), new Point(cageRight, y));
                z += ring.Spacing_mm;
            }
        }

        if (plan.PdaHeadStiffenerRing is { } headRing && headRing.EstimatedQuantity > 0)
        {
            for (int ri = 0; ri < headRing.EstimatedQuantity; ri++)
            {
                double y = zToY(headRing.ZStart_mm + ri * headRing.Spacing_mm);
                dc.DrawLine(PdaHeadSpiralPen, new Point(cageLeft - 1, y), new Point(cageRight + 1, y));
            }
        }

        // Main longitudinal bars (projected pile-local X)
        foreach (var bar in plan.MainBars)
        {
            double lx = bar.X_mm - plan.Pile.CenterX_mm;
            double bx = pileMidX + lx * xScale;
            double y1 = zToY(bar.ZStart_mm);
            double y2 = zToY(bar.ZEnd_mm);
            var pen = bar.SegmentIndex == 99
                ? PdaExtraBarLinePen
                : bar.BarTypeName.Equals("B1a", StringComparison.OrdinalIgnoreCase)
                    ? BottomBarLinePen
                    : MainBarLinePen;
            dc.DrawLine(pen, new Point(bx, y1), new Point(bx, y2));
            dc.DrawLine(pen, new Point(bx - 2, y1), new Point(bx + 2, y1));
            dc.DrawLine(pen, new Point(bx - 2, y2), new Point(bx + 2, y2));
        }

        // Top dowels (B5) with 180-deg hook indicator
        foreach (var dowel in plan.TopDowels)
        {
            double lx = dowel.X_mm - plan.Pile.CenterX_mm;
            double dx = pileMidX + lx * xScale;
            double y1 = zToY(dowel.ZStart_mm);
            double y2 = zToY(dowel.ZEnd_mm);
            dc.DrawLine(DowelPen, new Point(dx, y1), new Point(dx, y2));

            double hookDir = lx >= 0 ? -4.0 : 4.0;
            dc.DrawLine(DowelPen, new Point(dx, y2), new Point(dx + hookDir, y2));
            dc.DrawLine(DowelPen, new Point(dx + hookDir, y2), new Point(dx + hookDir, y2 + 5));
        }

        // PDA Test top impact head mesh (B6) U-hook indicator
        if (plan.HeadMeshBars.Count > 0)
        {
            double zMeshTop = plan.HeadMeshBars.Max(m => m.Z_mm);
            double ym = zToY(zMeshTop);
            double yHook = zToY(zMeshTop - 300.0);
            dc.DrawLine(PdaMeshPen, new Point(cageLeft, ym), new Point(cageRight, ym));
            dc.DrawLine(PdaMeshPen, new Point(cageLeft, ym), new Point(cageLeft, Math.Max(ym + 4, yHook)));
            dc.DrawLine(PdaMeshPen, new Point(cageRight, ym), new Point(cageRight, Math.Max(ym + 4, yHook)));
        }

        // Elevation ticks on the left
        DrawElevationTick(dc, pileLeft, yTop, $"ZTop {zTop / 1000.0:N2}m", dpi);
        DrawElevationTick(dc, pileLeft, yBot, $"ZBot {zBot / 1000.0:N2}m", dpi);
        if (zMax > zTop + 10.0)
            DrawElevationTick(dc, pileLeft, yMax, $"+{(zMax - zTop):N0}mm", dpi);
    }

    private static void DrawElevationTick(DrawingContext dc, double pileLeft, double y, string label, double dpi)
    {
        dc.DrawLine(TickPen, new Point(pileLeft - 8, y), new Point(pileLeft, y));
        var txt = MakeText(label, 8.8, TextMutedBrush, dpi, mono: true);
        double tx = Math.Max(4, pileLeft - 10 - txt.Width);
        dc.DrawText(txt, new Point(tx, y - txt.Height * 0.5));
    }

    private static FormattedText MakeText(string text, double size, Brush brush, double dpi, bool bold = false, bool mono = false)
    {
        var tf = mono ? MonoTypeface : UiTypeface;
        var weight = bold ? FontWeights.SemiBold : FontWeights.Normal;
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
