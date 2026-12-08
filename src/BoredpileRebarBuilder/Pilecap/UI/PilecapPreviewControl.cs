using System.Globalization;
using System.Windows;
using System.Windows.Media;
using BoredpileRebarBuilder.Pilecap.Models;

namespace BoredpileRebarBuilder.Pilecap.UI;

public sealed class PilecapPreviewControl : FrameworkElement
{
    public static readonly DependencyProperty PlanProperty =
        DependencyProperty.Register(
            nameof(Plan),
            typeof(PilecapPlan),
            typeof(PilecapPreviewControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private static readonly Typeface UiTypeface = new("Segoe UI");
    private static readonly Typeface MonoTypeface = new("Consolas");

    private static readonly Brush BgBrush = Freeze(new SolidColorBrush(Color.FromRgb(15, 23, 42)));
    private static readonly Brush PanelBgBrush = Freeze(new SolidColorBrush(Color.FromRgb(20, 30, 50)));
    private static readonly Brush ConcreteBrush = Freeze(new SolidColorBrush(Color.FromRgb(30, 41, 59)));
    private static readonly Brush LeanConcreteBrush = Freeze(new SolidColorBrush(Color.FromRgb(51, 65, 85)));
    private static readonly Brush PileFillBrush = Freeze(new SolidColorBrush(Color.FromArgb(30, 148, 163, 184)));
    private static readonly Brush PierFillBrush = Freeze(new SolidColorBrush(Color.FromArgb(42, 167, 139, 250)));

    private static readonly Brush TextPrimaryBrush = Freeze(new SolidColorBrush(Color.FromRgb(241, 245, 249)));
    private static readonly Brush TextMutedBrush = Freeze(new SolidColorBrush(Color.FromRgb(148, 163, 184)));

    private static readonly Brush C1Brush = Freeze(new SolidColorBrush(Color.FromRgb(96, 165, 250)));
    private static readonly Brush C2aBrush = Freeze(new SolidColorBrush(Color.FromRgb(59, 130, 246)));
    private static readonly Brush C2bBrush = Freeze(new SolidColorBrush(Color.FromRgb(34, 211, 238)));
    private static readonly Brush C3aBrush = Freeze(new SolidColorBrush(Color.FromRgb(52, 211, 153)));
    private static readonly Brush C3bBrush = Freeze(new SolidColorBrush(Color.FromRgb(163, 230, 53)));
    private static readonly Brush C3cBrush = Freeze(new SolidColorBrush(Color.FromRgb(45, 212, 191)));
    private static readonly Brush C4Brush = Freeze(new SolidColorBrush(Color.FromRgb(16, 185, 129)));
    private static readonly Brush C5Brush = Freeze(new SolidColorBrush(Color.FromRgb(192, 132, 252)));
    private static readonly Brush C6Brush = Freeze(new SolidColorBrush(Color.FromRgb(250, 204, 21)));
    private static readonly Brush C7Brush = Freeze(new SolidColorBrush(Color.FromRgb(249, 115, 22)));
    private static readonly Brush PierTextBrush = Freeze(new SolidColorBrush(Color.FromRgb(196, 181, 253)));

    private static readonly Pen BorderPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(51, 65, 85)), 1.0));
    private static readonly Pen ConcretePen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(100, 116, 139)), 1.4));
    private static readonly Pen LeanHatchPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(100, 116, 139)), 0.8));
    private static readonly Pen CoverPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(148, 163, 184)), 0.9)
    {
        DashStyle = new DashStyle(new double[] { 4, 3 }, 0)
    });
    private static readonly Pen PileDashedPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(148, 163, 184)), 1.1)
    {
        DashStyle = new DashStyle(new double[] { 4, 3 }, 0)
    });
    private static readonly Pen PierPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(167, 139, 250)), 1.3));
    private static readonly Pen PierDashedPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(167, 139, 250)), 1.0)
    {
        DashStyle = new DashStyle(new double[] { 3, 2 }, 0)
    });

    private static readonly Pen C1Pen = Freeze(new Pen(C1Brush, 1.2));
    private static readonly Pen C2aPen = Freeze(new Pen(C2aBrush, 1.5));
    private static readonly Pen C2bPen = Freeze(new Pen(C2bBrush, 1.5));
    private static readonly Pen C3aPen = Freeze(new Pen(C3aBrush, 1.5));
    private static readonly Pen C3bPen = Freeze(new Pen(C3bBrush, 1.4));
    private static readonly Pen C3cPen = Freeze(new Pen(C3cBrush, 1.4));
    private static readonly Pen C4Pen = Freeze(new Pen(C4Brush, 1.2));
    private static readonly Pen C5Pen = Freeze(new Pen(C5Brush, 1.2));
    private static readonly Pen C5aPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(232, 121, 249)), 1.1));
    private static readonly Pen C6Pen = Freeze(new Pen(C6Brush, 1.0));
    private static readonly Pen C7Pen = Freeze(new Pen(C7Brush, 1.6));
    private static readonly Pen C7SpanPen = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(110, 249, 115, 22)), 1.0)
    {
        DashStyle = new DashStyle(new double[] { 2, 2 }, 0)
    });
    private static readonly Pen DimPen = Freeze(new Pen(new SolidColorBrush(Color.FromRgb(100, 116, 139)), 0.9));

    public PilecapPlan? Plan
    {
        get => (PilecapPlan?)GetValue(PlanProperty);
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

        PilecapPlan? plan = Plan;
        if (plan is null || plan.Host.WidthX_mm <= 0 || plan.Host.LengthY_mm <= 0 || plan.Host.HeightZ_mm <= 0)
        {
            FormattedText emptyText = MakeText("Pratinjau pilecap tidak tersedia", 12, TextMutedBrush, dpi);
            dc.DrawText(emptyText, new Point((w - emptyText.Width) * 0.5, (h - emptyText.Height) * 0.5));
            return;
        }

        const double pad = 8;
        const double gap = 8;
        double innerW = Math.Max(120, w - pad * 2);
        double availH = Math.Max(120, h - pad * 2 - gap);
        double topH = Math.Max(80, availH * 0.55);
        double botH = Math.Max(70, availH - topH);

        var planRect = new Rect(pad, pad, innerW, topH);
        var sectionRect = new Rect(pad, pad + topH + gap, innerW, botH);

        DrawPlanPanel(dc, planRect, plan, dpi);
        DrawSectionPanel(dc, sectionRect, plan, dpi);
    }

    private static void DrawPlanPanel(DrawingContext dc, Rect rect, PilecapPlan plan, double dpi)
    {
        dc.DrawRoundedRectangle(PanelBgBrush, BorderPen, rect, 4, 4);

        PilecapGeometryInfo host = plan.Host;
        FormattedText title = MakeText("DENAH PILECAP (X–Y)", 10.5, TextPrimaryBrush, dpi, bold: true);
        dc.DrawText(title, new Point(rect.Left + 8, rect.Top + 6));

        string dimHeader =
            $"W×L×H: {host.WidthX_mm.ToString("N0", IdCulture)} × {host.LengthY_mm.ToString("N0", IdCulture)} × {host.HeightZ_mm.ToString("N0", IdCulture)} mm  |  " +
            $"LC: {host.LeanConcreteThickness_mm.ToString("N0", IdCulture)} mm";
        FormattedText headerRight = MakeText(dimHeader, 9.0, TextMutedBrush, dpi, mono: true);
        if (rect.Width - title.Width - 28 > headerRight.Width)
            dc.DrawText(headerRight, new Point(rect.Right - 8 - headerRight.Width, rect.Top + 7));

        double topMargin = 26;
        double bottomMargin = 24;
        double leftMargin = 38;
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
        var concreteRect = new Rect(cx - rectW * 0.5, cy - rectH * 0.5, rectW, rectH);
        dc.DrawRectangle(ConcreteBrush, ConcretePen, concreteRect);

        // Cover dashed box
        double cSidePx = plan.EffectiveCoverSide_mm * scale;
        if (rectW > cSidePx * 2 + 4 && rectH > cSidePx * 2 + 4)
        {
            var coverRect = new Rect(
                concreteRect.Left + cSidePx,
                concreteRect.Top + cSidePx,
                rectW - 2 * cSidePx,
                rectH - 2 * cSidePx);
            dc.DrawRectangle(null, CoverPen, coverRect);
        }

        // Detected Boredpiles (dashed circles)
        foreach (DetectedPileFootprint pile in host.DetectedPiles)
        {
            Point center = ToPt(pile.LocalX_mm, pile.LocalY_mm);
            double rPx = Math.Max(3.0, pile.Radius_mm * scale);
            dc.DrawEllipse(PileFillBrush, PileDashedPen, center, rPx, rPx);
            dc.DrawLine(DimPen, new Point(center.X - 3, center.Y), new Point(center.X + 3, center.Y));
            dc.DrawLine(DimPen, new Point(center.X, center.Y - 3), new Point(center.X, center.Y + 3));
        }

        // Detected Pier rectangle
        DetectedPierFootprint pier = host.DetectedPier;
        if (pier.HasPier && pier.MaxX_mm > pier.MinX_mm && pier.MaxY_mm > pier.MinY_mm)
        {
            Point pTL = ToPt(pier.MaxX_mm, pier.MinY_mm);
            Point pBR = ToPt(pier.MinX_mm, pier.MaxY_mm);
            var pierRect = new Rect(pTL, pBR);
            dc.DrawRectangle(PierFillBrush, PierPen, pierRect);

            FormattedText pierTxt = MakeText("PIER", 8.5, PierTextBrush, dpi, bold: true);
            if (pierRect.Width > pierTxt.Width + 4 && pierRect.Height > pierTxt.Height + 2)
            {
                dc.DrawText(pierTxt, new Point(
                    pierRect.Left + (pierRect.Width - pierTxt.Width) * 0.5,
                    pierRect.Top + (pierRect.Height - pierTxt.Height) * 0.5));
            }
        }

        // C5 / C5a perimeter bars in XY
        foreach (PilecapBarSetPlan set in plan.BarSets)
        {
            if (set.PolylinePoints.Count < 2) continue;

            if (set.Role.StartsWith("SideSkin-End", StringComparison.OrdinalIgnoreCase))
            {
                DrawPolylineXY(dc, set.PolylinePoints, C5Pen, ToPt);
            }
            else if (set.Role.StartsWith("SideSkin-Side", StringComparison.OrdinalIgnoreCase))
            {
                DrawPolylineXY(dc, set.PolylinePoints, C5aPen, ToPt);
            }
        }

        // C7 Support Chairs in orange rectangles/bars
        foreach (PilecapBarSetPlan set in plan.BarSets)
        {
            if (!set.Role.StartsWith("SupportChair", StringComparison.OrdinalIgnoreCase) ||
                set.PolylinePoints.Count < 3)
            {
                continue;
            }

            double xStart = set.PolylinePoints[0].X_mm;
            double y1 = set.PolylinePoints[0].Y_mm;
            double y2 = set.PolylinePoints[2].Y_mm;
            int count = Math.Max(1, set.FixedCount);
            double stepX = count > 1 ? set.ArrayLength_mm / (count - 1) : 0.0;

            double yCenter = 0.5 * (y1 + y2);
            Point spanA = ToPt(xStart, yCenter);
            Point spanB = ToPt(count > 1 ? xStart - set.ArrayLength_mm : xStart, yCenter);
            if (count > 1)
                dc.DrawLine(C7SpanPen, spanA, spanB);

            double barHalfThickness = Math.Clamp(scale * 38.0, 1.5, 2.8);
            for (int i = 0; i < count; i++)
            {
                double xPos = xStart - i * stepX;
                Point pt1 = ToPt(xPos, y1);
                Point pt2 = ToPt(xPos, y2);
                double left = Math.Min(pt1.X, pt2.X);
                double width = Math.Max(3.0, Math.Abs(pt2.X - pt1.X));
                double top = pt1.Y - barHalfThickness;
                dc.DrawRectangle(C7Brush, null, new Rect(left, top, width, barHalfThickness * 2.0));
            }
        }

        // C6 active vertical tie positions as bright dots
        double dotRadius = Math.Clamp(scale * 48.0, 1.6, 2.8);
        foreach (PilecapBarSetPlan set in plan.BarSets)
        {
            if (!set.Role.StartsWith("ShearTie", StringComparison.OrdinalIgnoreCase) ||
                set.PolylinePoints.Count == 0 ||
                set.TotalSlotCount <= 0)
            {
                continue;
            }

            double xFirst = set.PolylinePoints[0].X_mm;
            double yRow = set.PolylinePoints[0].Y_mm;
            int nSlots = set.TotalSlotCount;
            double stepX = nSlots > 1 ? set.ArrayLength_mm / (nSlots - 1) : 0.0;
            HashSet<int>? excluded = set.ExcludedBarIndices.Count > 0
                ? new HashSet<int>(set.ExcludedBarIndices)
                : null;

            for (int i = 0; i < nSlots; i++)
            {
                if (excluded is not null && excluded.Contains(i))
                    continue;

                double x = xFirst + i * stepX;
                Point dot = ToPt(x, yRow);
                dc.DrawEllipse(C6Brush, null, dot, dotRadius, dotRadius);
            }
        }

        // Dimension labels for W and L
        FormattedText lTxt = MakeText($"L = {host.LengthY_mm.ToString("N0", IdCulture)} mm (Y)", 8.8, TextMutedBrush, dpi, mono: true);
        dc.DrawText(lTxt, new Point(cx - lTxt.Width * 0.5, concreteRect.Bottom + 4));

        FormattedText wTxt = MakeText($"W={host.WidthX_mm.ToString("N0", IdCulture)}", 8.5, TextMutedBrush, dpi, mono: true);
        dc.DrawText(wTxt, new Point(rect.Left + 6, cy - wTxt.Height * 0.5));
    }

    private static void DrawSectionPanel(DrawingContext dc, Rect rect, PilecapPlan plan, double dpi)
    {
        dc.DrawRoundedRectangle(PanelBgBrush, BorderPen, rect, 4, 4);

        PilecapGeometryInfo host = plan.Host;
        FormattedText title = MakeText("POTONGAN MEMANJANG (Y–Z)", 10.5, TextPrimaryBrush, dpi, bold: true);
        dc.DrawText(title, new Point(rect.Left + 8, rect.Top + 6));

        string totalSummary = $"Total: {plan.TotalSets} set / {plan.TotalBars.ToString("N0", IdCulture)} btg";
        FormattedText sumTxt = MakeText(totalSummary, 9.2, C3aBrush, dpi, bold: true, mono: true);
        if (rect.Width - title.Width - 24 > sumTxt.Width)
            dc.DrawText(sumTxt, new Point(rect.Right - 8 - sumTxt.Width, rect.Top + 6));

        double topMargin = 28;
        double bottomMargin = 32;
        double leftMargin = 46;
        double rightMargin = 20;

        double drawW = Math.Max(40, rect.Width - leftMargin - rightMargin);
        double drawH = Math.Max(40, rect.Height - topMargin - bottomMargin);

        double lc = Math.Max(0.0, host.LeanConcreteThickness_mm);
        double totalDepthMm = host.HeightZ_mm + lc;
        double scale = Math.Min(drawW / host.LengthY_mm, drawH / Math.Max(500.0, totalDepthMm));

        double cx = rect.Left + leftMargin + drawW * 0.5;
        double drawnH = totalDepthMm * scale;
        double topZPx = rect.Top + topMargin + Math.Max(0.0, (drawH - drawnH) * 0.5);

        Point ToSec(double localY, double localZ) => new(cx + localY * scale, topZPx - localZ * scale);

        double rectW = host.LengthY_mm * scale;
        double structH = host.HeightZ_mm * scale;
        double lcH = lc * scale;

        var concreteRect = new Rect(cx - rectW * 0.5, topZPx, rectW, structH);
        dc.DrawRectangle(ConcreteBrush, ConcretePen, concreteRect);

        // Lean Concrete band below structural concrete with hatch lines
        if (lcH > 0.5)
        {
            var lcRect = new Rect(concreteRect.Left, concreteRect.Bottom, rectW, Math.Max(3.0, lcH));
            dc.DrawRectangle(LeanConcreteBrush, ConcretePen, lcRect);

            dc.PushClip(new RectangleGeometry(lcRect));
            for (double hx = lcRect.Left - lcRect.Height; hx < lcRect.Right + lcRect.Height; hx += 6.0)
            {
                dc.DrawLine(LeanHatchPen,
                    new Point(hx, lcRect.Bottom),
                    new Point(hx + lcRect.Height, lcRect.Top));
            }
            dc.Pop();

            FormattedText lcTxt = MakeText($"LC {lc:N0}", 8.0, TextMutedBrush, dpi, mono: true);
            dc.DrawText(lcTxt, new Point(Math.Max(rect.Left + 4, concreteRect.Left - lcTxt.Width - 4), lcRect.Top - 1));
        }

        // Cover box inside structural concrete
        double cSidePx = plan.EffectiveCoverSide_mm * scale;
        double cTopPx = plan.EffectiveCoverTop_mm * scale;
        double cBotPx = plan.EffectiveCoverBot_mm * scale;
        if (rectW > cSidePx * 2 + 4 && structH > cTopPx + cBotPx + 4)
        {
            dc.DrawRectangle(null, CoverPen, new Rect(
                concreteRect.Left + cSidePx,
                concreteRect.Top + cTopPx,
                rectW - 2 * cSidePx,
                structH - cTopPx - cBotPx));
        }

        // Subtle pier silhouette above Z=0 and pile stubs below lean concrete
        if (host.DetectedPier.HasPier && host.DetectedPier.MaxY_mm > host.DetectedPier.MinY_mm)
        {
            double pLeft = cx + host.DetectedPier.MinY_mm * scale;
            double pWidth = (host.DetectedPier.MaxY_mm - host.DetectedPier.MinY_mm) * scale;
            double stubH = Math.Min(12.0, topMargin * 0.45);
            dc.DrawRectangle(PierFillBrush, PierDashedPen, new Rect(pLeft, topZPx - stubH, pWidth, stubH));
        }

        var pileStubSeen = new HashSet<(int, int)>();
        double pileStubTop = concreteRect.Bottom + Math.Max(lcH, 0);
        double pileStubH = Math.Min(12.0, bottomMargin * 0.35);
        foreach (DetectedPileFootprint pile in host.DetectedPiles)
        {
            var key = ((int)Math.Round(pile.LocalY_mm), (int)Math.Round(pile.Radius_mm));
            if (!pileStubSeen.Add(key)) continue;
            double pLeft = cx + (pile.LocalY_mm - pile.Radius_mm) * scale;
            double pW = pile.Radius_mm * 2.0 * scale;
            dc.DrawRectangle(PileFillBrush, PileDashedPen, new Rect(pLeft, pileStubTop, pW, pileStubH));
        }

        // Draw rebar sets in section Y-Z
        foreach (PilecapBarSetPlan set in plan.BarSets)
        {
            if (set.PolylinePoints.Count < 2) continue;

            if (set.Role.Equals("TopTransversal", StringComparison.OrdinalIgnoreCase))
            {
                // Draw U-bar end leg projection and top transversal bar dots
                Point pTop = ToSec(set.PolylinePoints[1].Y_mm, set.PolylinePoints[1].Z_mm);
                Point pBot = ToSec(set.PolylinePoints[0].Y_mm, set.PolylinePoints[0].Z_mm);
                dc.DrawLine(C1Pen, pTop, pBot);

                double yEnd = set.PolylinePoints[1].Y_mm + set.ArrayLength_mm;
                Point pTopEnd = ToSec(yEnd, set.PolylinePoints[1].Z_mm);
                Point pBotEnd = ToSec(yEnd, set.PolylinePoints[0].Z_mm);
                dc.DrawLine(C1Pen, pTopEnd, pBotEnd);

                int n = Math.Max(2, set.TotalSlotCount);
                double stepY = set.ArrayLength_mm / Math.Max(1, n - 1);
                int stride = Math.Max(1, n / 35);
                for (int i = 0; i < n; i += stride)
                {
                    Point dot = ToSec(set.PolylinePoints[1].Y_mm + i * stepY, set.PolylinePoints[1].Z_mm);
                    dc.DrawEllipse(C1Brush, null, dot, 1.3, 1.3);
                }
            }
            else if (set.Role.StartsWith("TopLongitudinal", StringComparison.OrdinalIgnoreCase))
            {
                Pen pen = set.Role.EndsWith("Short", StringComparison.OrdinalIgnoreCase) ? C2bPen : C2aPen;
                double yShiftPx = set.Role.EndsWith("Short", StringComparison.OrdinalIgnoreCase) ? 1.4 : -1.0;
                DrawPolylineYZ(dc, set.PolylinePoints, pen, ToSec, yShiftPx);
            }
            else if (set.Role.StartsWith("BottomLongitudinal", StringComparison.OrdinalIgnoreCase))
            {
                Pen pen = set.Role.EndsWith("Straight", StringComparison.OrdinalIgnoreCase)
                    ? C3aPen
                    : set.Role.EndsWith("ShortSplice", StringComparison.OrdinalIgnoreCase)
                        ? C3bPen
                        : C3cPen;
                double yShiftPx = set.Role.EndsWith("Straight", StringComparison.OrdinalIgnoreCase)
                    ? 1.5
                    : set.Role.EndsWith("ShortSplice", StringComparison.OrdinalIgnoreCase)
                        ? -1.2
                        : -0.2;
                DrawPolylineYZ(dc, set.PolylinePoints, pen, ToSec, yShiftPx);
            }
            else if (set.Role.Equals("BottomTransversal", StringComparison.OrdinalIgnoreCase))
            {
                Point pTop = ToSec(set.PolylinePoints[0].Y_mm, set.PolylinePoints[0].Z_mm);
                Point pBot = ToSec(set.PolylinePoints[1].Y_mm, set.PolylinePoints[1].Z_mm);
                dc.DrawLine(C4Pen, pTop, pBot);

                double yEnd = set.PolylinePoints[1].Y_mm + set.ArrayLength_mm;
                Point pTopEnd = ToSec(yEnd, set.PolylinePoints[0].Z_mm);
                Point pBotEnd = ToSec(yEnd, set.PolylinePoints[1].Z_mm);
                dc.DrawLine(C4Pen, pTopEnd, pBotEnd);

                int n = Math.Max(2, set.TotalSlotCount);
                double stepY = set.ArrayLength_mm / Math.Max(1, n - 1);
                int stride = Math.Max(1, n / 35);
                for (int i = 0; i < n; i += stride)
                {
                    Point dot = ToSec(set.PolylinePoints[1].Y_mm + i * stepY, set.PolylinePoints[1].Z_mm);
                    dc.DrawEllipse(C4Brush, null, dot, 1.4, 1.4);
                }
            }
            else if (set.Role.StartsWith("SideSkin", StringComparison.OrdinalIgnoreCase))
            {
                Pen pen = set.Role.StartsWith("SideSkin-End", StringComparison.OrdinalIgnoreCase) ? C5Pen : C5aPen;
                int count = Math.Max(1, set.FixedCount);
                double stepZ = count > 1 ? set.ArrayLength_mm / (count - 1) : 0.0;
                double zBase = set.PolylinePoints[0].Z_mm;
                double yA = set.PolylinePoints.Min(p => p.Y_mm);
                double yB = set.PolylinePoints.Max(p => p.Y_mm);

                for (int i = 0; i < count; i++)
                {
                    double z = zBase + i * stepZ;
                    dc.DrawLine(pen, ToSec(yA, z), ToSec(yB, z));
                }
            }
            else if (set.Role.StartsWith("ShearTie", StringComparison.OrdinalIgnoreCase))
            {
                Point p0 = ToSec(set.PolylinePoints[0].Y_mm, set.PolylinePoints[0].Z_mm);
                Point p1 = ToSec(set.PolylinePoints[1].Y_mm, set.PolylinePoints[1].Z_mm);
                dc.DrawLine(C6Pen, p0, p1);
                // Top 135 deg & bottom 90 deg hook indicators
                dc.DrawLine(C6Pen, p0, new Point(p0.X + 3.0, p0.Y + 3.0));
                dc.DrawLine(C6Pen, p1, new Point(p1.X + 3.0, p1.Y));
            }
            else if (set.Role.StartsWith("SupportChair", StringComparison.OrdinalIgnoreCase))
            {
                DrawPolylineYZ(dc, set.PolylinePoints, C7Pen, ToSec, 0.0);
                // Bottom hooks
                Point bStart = ToSec(set.PolylinePoints[0].Y_mm, set.PolylinePoints[0].Z_mm);
                Point bEnd = ToSec(set.PolylinePoints[^1].Y_mm, set.PolylinePoints[^1].Z_mm);
                dc.DrawLine(C7Pen, bStart, new Point(bStart.X - 3.5, bStart.Y));
                dc.DrawLine(C7Pen, bEnd, new Point(bEnd.X + 3.5, bEnd.Y));
            }
        }

        // Height label on the left
        FormattedText hTxt = MakeText($"H={host.HeightZ_mm.ToString("N0", IdCulture)}", 8.5, TextMutedBrush, dpi, mono: true);
        dc.DrawText(hTxt, new Point(rect.Left + 4, topZPx + structH * 0.5 - hTxt.Height * 0.5));

        // Compact color legend along bottom of section panel
        DrawLegend(dc, rect.Left + 8, rect.Bottom - 16, dpi);
    }

    private static void DrawPolylineXY(
        DrawingContext dc,
        IReadOnlyList<LocalPoint3D> points,
        Pen pen,
        Func<double, double, Point> toPt)
    {
        for (int i = 0; i < points.Count - 1; i++)
        {
            Point a = toPt(points[i].X_mm, points[i].Y_mm);
            Point b = toPt(points[i + 1].X_mm, points[i + 1].Y_mm);
            dc.DrawLine(pen, a, b);
        }
    }

    private static void DrawPolylineYZ(
        DrawingContext dc,
        IReadOnlyList<LocalPoint3D> points,
        Pen pen,
        Func<double, double, Point> toSec,
        double yScreenOffsetPx)
    {
        for (int i = 0; i < points.Count - 1; i++)
        {
            Point a = toSec(points[i].Y_mm, points[i].Z_mm);
            Point b = toSec(points[i + 1].Y_mm, points[i + 1].Z_mm);
            dc.DrawLine(pen,
                new Point(a.X, a.Y + yScreenOffsetPx),
                new Point(b.X, b.Y + yScreenOffsetPx));
        }
    }

    private static void DrawLegend(DrawingContext dc, double startX, double y, double dpi)
    {
        (string Label, Brush Brush)[] items =
        {
            ("C1/C2 Atas", C2aBrush),
            ("C3/C4 Bawah", C3aBrush),
            ("C5/C5a Pinggang", C5Brush),
            ("C6 Geser", C6Brush),
            ("C7 Chair", C7Brush)
        };

        double x = startX;
        foreach ((string label, Brush brush) in items)
        {
            dc.DrawRectangle(brush, null, new Rect(x, y + 3, 7, 7));
            FormattedText txt = MakeText(label, 8.2, TextMutedBrush, dpi);
            dc.DrawText(txt, new Point(x + 10, y));
            x += 10 + txt.Width + 12;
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
