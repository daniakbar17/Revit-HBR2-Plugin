using System.Globalization;
using System.Windows;
using System.Windows.Media;
using BoredpileRebarBuilder.Column.Models;

namespace BoredpileRebarBuilder.Column.UI;

public sealed class ColumnPreviewControl : FrameworkElement
{
    public static readonly DependencyProperty PlanProperty =
        DependencyProperty.Register(
            nameof(Plan),
            typeof(ColumnPlan),
            typeof(ColumnPreviewControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private static readonly Typeface UiTypeface = new("Segoe UI");
    private static readonly Typeface MonoTypeface = new("Consolas");

    private static readonly Brush BgBrush = Freeze(new SolidColorBrush(Color.FromRgb(15, 23, 42)));
    private static readonly Brush PanelBgBrush = Freeze(new SolidColorBrush(Color.FromRgb(20, 30, 50)));
    private static readonly Brush ConcreteBrush = Freeze(new SolidColorBrush(Color.FromRgb(30, 41, 59)));
    private static readonly Brush AdjacentFillBrush = Freeze(new SolidColorBrush(Color.FromArgb(24, 148, 163, 184)));

    private static readonly Brush TextPrimaryBrush = Freeze(new SolidColorBrush(Color.FromRgb(241, 245, 249)));
    private static readonly Brush TextMutedBrush = Freeze(new SolidColorBrush(Color.FromRgb(148, 163, 184)));

    private static readonly Brush MainBarBrush = Freeze(new SolidColorBrush(Color.FromRgb(248, 113, 113)));
    private static readonly Brush Tier2BarBrush = Freeze(new SolidColorBrush(Color.FromRgb(251, 146, 60)));
    private static readonly Brush Tier3BarBrush = Freeze(new SolidColorBrush(Color.FromRgb(244, 114, 182)));
    private static readonly Brush HoopBrush = Freeze(new SolidColorBrush(Color.FromRgb(56, 189, 248)));
    private static readonly Brush UpperHoopBrush = Freeze(new SolidColorBrush(Color.FromRgb(96, 165, 250)));
    private static readonly Brush CrossTieYBrush = Freeze(new SolidColorBrush(Color.FromRgb(251, 191, 36)));
    private static readonly Brush CrossTieXBrush = Freeze(new SolidColorBrush(Color.FromRgb(52, 211, 153)));

    private static readonly Pen BorderPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(51, 65, 85)), 1.0));
    private static readonly Pen ConcretePen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(100, 116, 139)), 1.4));
    private static readonly Pen CoverPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(148, 163, 184)), 0.9)
    {
        DashStyle = new DashStyle(new double[] { 4, 3 }, 0)
    });
    private static readonly Pen AdjacentDashedPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(148, 163, 184)), 1.0)
    {
        DashStyle = new DashStyle(new double[] { 4, 3 }, 0)
    });

    private static readonly Pen HoopPen = Freeze(new Pen(HoopBrush, 1.5));
    private static readonly Pen UpperHoopPen = Freeze(new Pen(UpperHoopBrush, 1.2));
    private static readonly Pen CrossTieYPen = Freeze(new Pen(CrossTieYBrush, 1.15));
    private static readonly Pen CrossTieXPen = Freeze(new Pen(CrossTieXBrush, 1.15));
    private static readonly Pen Tier1Pen = Freeze(new Pen(MainBarBrush, 1.5));
    private static readonly Pen Tier2Pen = Freeze(new Pen(Tier2BarBrush, 1.5));
    private static readonly Pen Tier3Pen = Freeze(new Pen(Tier3BarBrush, 1.5));

    public ColumnPlan? Plan
    {
        get => (ColumnPlan?)GetValue(PlanProperty);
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

        ColumnPlan? plan = Plan;
        if (plan is null || plan.Host.WidthX_mm <= 0 || plan.Host.LengthY_mm <= 0 || plan.Host.HeightZ_mm <= 0)
        {
            FormattedText emptyText = MakeText("Pratinjau kolom tidak tersedia", 12, TextMutedBrush, dpi);
            dc.DrawText(emptyText, new Point((w - emptyText.Width) * 0.5, (h - emptyText.Height) * 0.5));
            return;
        }

        const double pad = 8;
        const double gap = 8;
        double innerW = Math.Max(120, w - pad * 2);
        double availH = Math.Max(120, h - pad * 2 - gap);
        double topH = Math.Max(90, availH * 0.52);
        double botH = Math.Max(80, availH - topH);

        var sectionRect = new Rect(pad, pad, innerW, topH);
        var elevRect = new Rect(pad, pad + topH + gap, innerW, botH);

        DrawCrossSectionPanel(dc, sectionRect, plan, dpi);
        DrawElevationPanel(dc, elevRect, plan, dpi);
    }

    private static void DrawCrossSectionPanel(DrawingContext dc, Rect rect, ColumnPlan plan, double dpi)
    {
        dc.DrawRoundedRectangle(PanelBgBrush, BorderPen, rect, 4, 4);

        ColumnGeometryInfo host = plan.Host;
        FormattedText title = MakeText("POTONGAN PENAMPANG KOLOM X–Y", 10.5, TextPrimaryBrush, dpi, bold: true);
        dc.DrawText(title, new Point(rect.Left + 8, rect.Top + 6));

        string dimHeader =
            $"W×L×H: {host.WidthX_mm.ToString("N0", IdCulture)} × {host.LengthY_mm.ToString("N0", IdCulture)} × {host.HeightZ_mm.ToString("N0", IdCulture)} mm  |  " +
            $"R: {host.CornerRadius_mm.ToString("N0", IdCulture)} mm";
        FormattedText headerRight = MakeText(dimHeader, 9.0, TextMutedBrush, dpi, mono: true);
        if (rect.Width - title.Width - 28 > headerRight.Width)
            dc.DrawText(headerRight, new Point(rect.Right - 8 - headerRight.Width, rect.Top + 7));

        double topMargin = 26;
        double bottomMargin = 22;
        double leftMargin = 48;
        double rightMargin = 20;

        double drawW = Math.Max(40, rect.Width - leftMargin - rightMargin);
        double drawH = Math.Max(40, rect.Height - topMargin - bottomMargin);

        // Local Y is horizontal [-L/2, +L/2]; Local X is vertical [-W/2, +W/2] (+X up)
        double scale = Math.Min(drawW / host.LengthY_mm, drawH / host.WidthX_mm);
        double cx = rect.Left + leftMargin + drawW * 0.5;
        double cy = rect.Top + topMargin + drawH * 0.5;

        Point ToPt(double localX, double localY) => new(cx + localY * scale, cy - localX * scale);

        double rectW = host.LengthY_mm * scale;
        double rectH = host.WidthX_mm * scale;
        double cornerPx = Math.Max(0.0, host.CornerRadius_mm * scale);
        var concreteRect = new Rect(cx - rectW * 0.5, cy - rectH * 0.5, rectW, rectH);
        dc.DrawRoundedRectangle(ConcreteBrush, ConcretePen, concreteRect, cornerPx, cornerPx);

        // Cover dashed outline
        double cSidePx = plan.EffectiveCoverSide_mm * scale;
        if (rectW > cSidePx * 2 + 4 && rectH > cSidePx * 2 + 4)
        {
            double coverCornerPx = Math.Max(0.0, (host.CornerRadius_mm - plan.EffectiveCoverSide_mm) * scale);
            var coverRect = new Rect(
                concreteRect.Left + cSidePx,
                concreteRect.Top + cSidePx,
                rectW - 2 * cSidePx,
                rectH - 2 * cSidePx);
            dc.DrawRoundedRectangle(null, CoverPen, coverRect, coverCornerPx, coverCornerPx);
        }

        // Choose Bottom zone transverse sets (or fallback to Upper zone if Bottom disabled)
        bool hasBottomTransverse = plan.BarSets.Any(s => s.GroupName.StartsWith("Bottom", StringComparison.OrdinalIgnoreCase));
        string hoopGroup = hasBottomTransverse ? "BottomHoop" : "UpperHoop";
        string tieYGroup = hasBottomTransverse ? "BottomCrossTieY" : "UpperCrossTieY";
        string tieXGroup = hasBottomTransverse ? "BottomCrossTieX" : "UpperCrossTieX";

        // Cross-Ties Y (P4 in amber) & X (P5 in emerald)
        foreach (ColumnBarSetPlan set in plan.BarSets)
        {
            if (set.Segments.Count == 0) continue;

            if (set.GroupName.Equals(tieYGroup, StringComparison.OrdinalIgnoreCase))
            {
                DrawSegmentsXY(dc, set.Segments, CrossTieYPen, ToPt);
                DrawCrossTieHookTicksXY(dc, set.Segments[0], CrossTieYPen, ToPt, isYDirection: true);
            }
            else if (set.GroupName.Equals(tieXGroup, StringComparison.OrdinalIgnoreCase))
            {
                DrawSegmentsXY(dc, set.Segments, CrossTieXPen, ToPt);
                DrawCrossTieHookTicksXY(dc, set.Segments[0], CrossTieXPen, ToPt, isYDirection: false);
            }
        }

        // Overlapping U-Hoops (P3 in cyan) with 135° inward hooks
        foreach (ColumnBarSetPlan set in plan.BarSets)
        {
            if (!set.GroupName.Equals(hoopGroup, StringComparison.OrdinalIgnoreCase) || set.Segments.Count == 0)
                continue;

            DrawSegmentsXY(dc, set.Segments, HoopPen, ToPt);

            // Draw subtle 135° inward hook ticks at both open ends of U-hoop
            ColumnPoint3D startPt = set.Segments[0].Start;
            ColumnPoint3D endPt = set.Segments[^1].End;
            bool isLeft = set.Role.EndsWith("Left", StringComparison.OrdinalIgnoreCase);
            double dirX = isLeft ? -1.0 : 1.0;

            Point sPx = ToPt(startPt.X_mm, startPt.Y_mm);
            dc.DrawLine(HoopPen, sPx, new Point(sPx.X + 4.5, sPx.Y + dirX * 4.5));

            Point ePx = ToPt(endPt.X_mm, endPt.Y_mm);
            dc.DrawLine(HoopPen, ePx, new Point(ePx.X - 4.5, ePx.Y + dirX * 4.5));
        }

        // Longitudinal main bars (P1a/P1b/P2a) as bright red/coral dots around perimeter
        double dotRadius = Math.Clamp(scale * 24.0, 1.8, 3.0);
        foreach (ColumnBarSetPlan set in plan.BarSets)
        {
            if (!set.Role.EndsWith("-Tier1", StringComparison.OrdinalIgnoreCase) || set.Segments.Count < 2)
                continue;

            ColumnPoint3D pStart = set.Segments[1].Start;
            int count = Math.Max(1, set.BarCount);
            double step = count > 1 ? set.ArrayLength_mm / (count - 1) : 0.0;

            for (int i = 0; i < count; i++)
            {
                double dist = i * step;
                double bx = pStart.X_mm + set.Normal.X * dist;
                double by = pStart.Y_mm + set.Normal.Y * dist;
                Point pt = ToPt(bx, by);
                dc.DrawEllipse(MainBarBrush, null, pt, dotRadius, dotRadius);
            }
        }

        // Dimension labels
        FormattedText lTxt = MakeText($"L = {host.LengthY_mm.ToString("N0", IdCulture)} mm (Y)", 8.8, TextMutedBrush, dpi, mono: true);
        dc.DrawText(lTxt, new Point(cx - lTxt.Width * 0.5, concreteRect.Bottom + 4));

        FormattedText wTxt = MakeText($"W={host.WidthX_mm.ToString("N0", IdCulture)}", 8.5, TextMutedBrush, dpi, mono: true);
        dc.DrawText(wTxt, new Point(rect.Left + 6, cy - wTxt.Height * 0.5));
    }

    private static void DrawElevationPanel(DrawingContext dc, Rect rect, ColumnPlan plan, double dpi)
    {
        dc.DrawRoundedRectangle(PanelBgBrush, BorderPen, rect, 4, 4);

        ColumnGeometryInfo host = plan.Host;
        FormattedText title = MakeText("ELEVASI VERTIKAL (Y–Z)", 10.5, TextPrimaryBrush, dpi, bold: true);
        dc.DrawText(title, new Point(rect.Left + 8, rect.Top + 6));

        string totalSummary = $"Total: {plan.TotalSets} set / {plan.TotalBars.ToString("N0", IdCulture)} btg";
        FormattedText sumTxt = MakeText(totalSummary, 9.2, CrossTieXBrush, dpi, bold: true, mono: true);
        if (rect.Width - title.Width - 24 > sumTxt.Width)
            dc.DrawText(sumTxt, new Point(rect.Right - 8 - sumTxt.Width, rect.Top + 6));

        double topMargin = 28;
        double bottomMargin = 30;
        double leftMargin = 54;
        double rightMargin = 20;

        double drawW = Math.Max(40, rect.Width - leftMargin - rightMargin);
        double drawH = Math.Max(40, rect.Height - topMargin - bottomMargin);

        // Determine Z range across column, pilecap, pierhead, and bars
        double zMin = 0.0;
        if (host.HasPilecapBelow && host.DetectedPilecapDepth_mm > 0)
            zMin = Math.Min(zMin, -host.DetectedPilecapDepth_mm);

        double zMax = host.HeightZ_mm;
        if (host.HasPierheadAbove && host.DetectedPierheadHeight_mm > 0)
            zMax = Math.Max(zMax, host.HeightZ_mm + host.DetectedPierheadHeight_mm);

        foreach (ColumnBarSetPlan set in plan.BarSets)
        {
            foreach (ColumnCurveSegment seg in set.Segments)
            {
                zMin = Math.Min(zMin, Math.Min(seg.Start.Z_mm, seg.End.Z_mm));
                zMax = Math.Max(zMax, Math.Max(seg.Start.Z_mm, seg.End.Z_mm));
            }
            if (set.Normal.Z > 0.5 && set.Segments.Count > 0)
                zMax = Math.Max(zMax, set.Segments[0].Start.Z_mm + set.ArrayLength_mm);
        }

        double totalZSpan = Math.Max(1000.0, zMax - zMin);
        double scaleZ = drawH / totalZSpan;
        // Widen horizontal Y scale slightly so vertical tiers & splice laps are clearly readable on tall piers
        double scaleY = Math.Min(drawW * 0.42 / host.LengthY_mm, scaleZ * 2.6);

        double cx = rect.Left + leftMargin + drawW * 0.5;
        double topPx = rect.Top + topMargin;

        Point ToElev(double localY, double localZ) => new(cx + localY * scaleY, topPx + (zMax - localZ) * scaleZ);

        // Adjacent Pilecap silhouette below (Z: -DetectedPilecapDepth_mm .. 0)
        if (host.HasPilecapBelow && host.DetectedPilecapDepth_mm > 0)
        {
            double pcW = Math.Min(drawW * 0.85, host.LengthY_mm * scaleY * 2.2);
            Point pcTL = new(cx - pcW * 0.5, ToElev(0, 0).Y);
            Point pcBR = new(cx + pcW * 0.5, ToElev(0, -host.DetectedPilecapDepth_mm).Y);
            dc.DrawRectangle(AdjacentFillBrush, AdjacentDashedPen, new Rect(pcTL, pcBR));
        }

        // Adjacent Pierhead silhouette above (Z: HeightZ .. HeightZ + DetectedPierheadHeight)
        if (host.HasPierheadAbove && host.DetectedPierheadHeight_mm > 0)
        {
            double phW = Math.Min(drawW * 0.78, host.LengthY_mm * scaleY * 2.0);
            Point phTL = new(cx - phW * 0.5, ToElev(0, host.HeightZ_mm + host.DetectedPierheadHeight_mm).Y);
            Point phBR = new(cx + phW * 0.5, ToElev(0, host.HeightZ_mm).Y);
            dc.DrawRectangle(AdjacentFillBrush, AdjacentDashedPen, new Rect(phTL, phBR));
        }

        // Column shaft (0 .. HeightZ_mm)
        Point colTL = ToElev(-host.LengthY_mm * 0.5, host.HeightZ_mm);
        Point colBR = ToElev(host.LengthY_mm * 0.5, 0.0);
        var colRect = new Rect(colTL, colBR);
        dc.DrawRectangle(ConcreteBrush, ConcretePen, colRect);

        // Transverse ties in elevation (@100 bottom vs @200 upper)
        foreach (ColumnBarSetPlan set in plan.BarSets)
        {
            if (!set.Role.EndsWith("Hoop-Left", StringComparison.OrdinalIgnoreCase) || set.Segments.Count == 0)
                continue;

            bool isUpper = set.GroupName.StartsWith("Upper", StringComparison.OrdinalIgnoreCase);
            Pen tiePen = isUpper ? UpperHoopPen : HoopPen;

            double zBase = set.Segments[0].Start.Z_mm;
            int n = Math.Max(2, set.BarCount);
            double stepZ = set.ArrayLength_mm / Math.Max(1, n - 1);
            double yLeft = -host.LengthY_mm * 0.5 + plan.EffectiveCoverSide_mm;
            double yRight = host.LengthY_mm * 0.5 - plan.EffectiveCoverSide_mm;

            // Keep minimum ~2.5px spacing in dense zone and ~5px in upper zone so density contrast is visible
            int minPxGap = isUpper ? 5 : 2;
            double lastDrawnY = double.NegativeInfinity;

            for (int i = 0; i < n; i++)
            {
                double z = zBase + i * stepZ;
                Point pL = ToElev(yLeft, z);
                if (i == n - 1 || Math.Abs(pL.Y - lastDrawnY) >= minPxGap)
                {
                    Point pR = ToElev(yRight, z);
                    dc.DrawLine(tiePen, pL, pR);
                    lastDrawnY = pL.Y;
                }
            }
        }

        // Longitudinal tiers (Tier1, Tier2, Tier3) on left & right faces with splice laps & bottom L-feet
        foreach (ColumnBarSetPlan set in plan.BarSets)
        {
            if (!set.GroupName.Equals("MainShort", StringComparison.OrdinalIgnoreCase) || set.Segments.Count == 0)
                continue;

            Pen tierPen = set.Role.EndsWith("Tier1", StringComparison.OrdinalIgnoreCase)
                ? Tier1Pen
                : set.Role.EndsWith("Tier2", StringComparison.OrdinalIgnoreCase)
                    ? Tier2Pen
                    : Tier3Pen;

            // Slight horizontal pixel offset between tiers so contact splice laps are visibly distinct
            double xShiftPx = set.Role.EndsWith("Tier2", StringComparison.OrdinalIgnoreCase)
                ? (set.Role.Contains("PosY", StringComparison.OrdinalIgnoreCase) ? -2.2 : 2.2)
                : 0.0;

            foreach (ColumnCurveSegment seg in set.Segments)
            {
                Point a = ToElev(seg.Start.Y_mm, seg.Start.Z_mm);
                Point b = ToElev(seg.End.Y_mm, seg.End.Z_mm);
                dc.DrawLine(tierPen, new Point(a.X + xShiftPx, a.Y), new Point(b.X + xShiftPx, b.Y));
            }
        }

        // Elevation labels on the left
        FormattedText hTxt = MakeText($"H={host.HeightZ_mm.ToString("N0", IdCulture)}", 8.3, TextMutedBrush, dpi, mono: true);
        dc.DrawText(hTxt, new Point(rect.Left + 4, (colRect.Top + colRect.Bottom) * 0.5 - hTxt.Height * 0.5));

        FormattedText z0Txt = MakeText("Z=0", 8.0, TextMutedBrush, dpi, mono: true);
        dc.DrawText(z0Txt, new Point(rect.Left + 4, colRect.Bottom - z0Txt.Height * 0.5));

        // Compact legend at bottom
        DrawLegend(dc, rect.Left + 8, rect.Bottom - 16, dpi);
    }

    private static void DrawSegmentsXY(
        DrawingContext dc,
        IReadOnlyList<ColumnCurveSegment> segments,
        Pen pen,
        Func<double, double, Point> toPt)
    {
        if (segments.Count == 0) return;

        var geo = new StreamGeometry();
        using (StreamGeometryContext ctx = geo.Open())
        {
            ctx.BeginFigure(toPt(segments[0].Start.X_mm, segments[0].Start.Y_mm), isFilled: false, isClosed: false);
            foreach (ColumnCurveSegment seg in segments)
            {
                Point endPt = toPt(seg.End.X_mm, seg.End.Y_mm);
                if (seg.Kind == ColumnCurveKind.Arc && seg.MidPoint.HasValue)
                {
                    Point midPt = toPt(seg.MidPoint.Value.X_mm, seg.MidPoint.Value.Y_mm);
                    // Approximate 90-deg corner arc cleanly through MidPoint via QuadraticBezier or ArcSegment
                    double radius = Math.Max(2.0, (endPt - toPt(seg.Start.X_mm, seg.Start.Y_mm)).Length / Math.Sqrt(2.0));
                    SweepDirection sweep = ComputeSweepDirection(
                        toPt(seg.Start.X_mm, seg.Start.Y_mm), midPt, endPt);
                    ctx.ArcTo(endPt, new Size(radius, radius), 0, isLargeArc: false, sweepDirection: sweep, isStroked: true, isSmoothJoin: true);
                }
                else
                {
                    ctx.LineTo(endPt, isStroked: true, isSmoothJoin: true);
                }
            }
        }
        geo.Freeze();
        dc.DrawGeometry(null, pen, geo);
    }

    private static SweepDirection ComputeSweepDirection(Point start, Point mid, Point end)
    {
        double cross = (mid.X - start.X) * (end.Y - mid.Y) - (mid.Y - start.Y) * (end.X - mid.X);
        return cross >= 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise;
    }

    private static void DrawCrossTieHookTicksXY(
        DrawingContext dc,
        ColumnCurveSegment seg,
        Pen pen,
        Func<double, double, Point> toPt,
        bool isYDirection)
    {
        Point p0 = toPt(seg.Start.X_mm, seg.Start.Y_mm);
        Point p1 = toPt(seg.End.X_mm, seg.End.Y_mm);
        if (isYDirection)
        {
            dc.DrawLine(pen, p0, new Point(p0.X + 3.0, p0.Y + 3.0));
            dc.DrawLine(pen, p1, new Point(p1.X + 3.0, p1.Y));
        }
        else
        {
            dc.DrawLine(pen, p0, new Point(p0.X + 3.0, p0.Y - 3.0));
            dc.DrawLine(pen, p1, new Point(p1.X, p1.Y - 3.0));
        }
    }

    private static void DrawLegend(DrawingContext dc, double startX, double y, double dpi)
    {
        (string Label, Brush Brush)[] items =
        {
            ("Utama T1", MainBarBrush),
            ("T2/T3 Splice", Tier2BarBrush),
            ("P3 U-Hoop", HoopBrush),
            ("P4 Tie-Y", CrossTieYBrush),
            ("P5 Tie-X", CrossTieXBrush)
        };

        double x = startX;
        foreach ((string label, Brush brush) in items)
        {
            dc.DrawRectangle(brush, null, new Rect(x, y + 3, 7, 7));
            FormattedText txt = MakeText(label, 8.2, TextMutedBrush, dpi);
            dc.DrawText(txt, new Point(x + 10, y));
            x += 10 + txt.Width + 10;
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
