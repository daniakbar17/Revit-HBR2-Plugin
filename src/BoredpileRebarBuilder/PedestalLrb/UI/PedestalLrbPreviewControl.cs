using System.Globalization;
using System.Windows;
using System.Windows.Media;
using BoredpileRebarBuilder.PedestalLrb.Models;

namespace BoredpileRebarBuilder.PedestalLrb.UI;

/// <summary>
/// 2-panel 2D preview (Top Plan X-Y and Elevation X-Z) for Pedestal LRB reinforcement.
/// </summary>
public sealed class PedestalLrbPreviewControl : FrameworkElement
{
    public static readonly DependencyProperty PlanProperty =
        DependencyProperty.Register(
            nameof(Plan),
            typeof(PedestalLrbPlan),
            typeof(PedestalLrbPreviewControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public PedestalLrbPlan? Plan
    {
        get => (PedestalLrbPlan?)GetValue(PlanProperty);
        set => SetValue(PlanProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        double w = ActualWidth;
        double h = ActualHeight;
        if (w < 40 || h < 40)
            return;

        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(248, 250, 252)), null, new Rect(0, 0, w, h));

        if (Plan is null || Plan.Geometry.LengthX_mm <= 0 || Plan.Geometry.WidthY_mm <= 0)
            return;

        double pad = 16;
        double midX = w * 0.5;
        var leftRect = new Rect(pad, pad, Math.Max(40, midX - pad * 1.5), Math.Max(40, h - pad * 2));
        var rightRect = new Rect(midX + pad * 0.5, pad, Math.Max(40, w - midX - pad * 1.5), Math.Max(40, h - pad * 2));

        DrawPlanView(dc, leftRect, Plan);
        DrawElevationView(dc, rightRect, Plan);
    }

    private static void DrawPlanView(DrawingContext dc, Rect rect, PedestalLrbPlan plan)
    {
        DrawTitle(dc, rect, "Denah (Tampak Atas X–Y)");

        double innerTop = rect.Top + 22;
        double availW = rect.Width - 20;
        double availH = rect.Height - 32;
        if (availW <= 10 || availH <= 10) return;

        double lx = plan.Geometry.LengthX_mm;
        double wy = plan.Geometry.WidthY_mm;
        double scale = Math.Min(availW / lx, availH / wy) * 0.86;
        double cx = rect.Left + rect.Width * 0.5;
        double cy = innerTop + availH * 0.5;

        double rw = lx * scale;
        double rh = wy * scale;
        var concretePen = new Pen(new SolidColorBrush(Color.FromRgb(71, 85, 105)), 1.6);
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(226, 232, 240)), concretePen,
            new Rect(cx - rw * 0.5, cy - rh * 0.5, rw, rh));

        foreach (PedestalLrbBarSetPlan set in plan.BarSets)
        {
            if (set.Segments.Count == 0) continue;

            if (set.IsStirrupTie)
            {
                var color = set.BarTypeName.Contains("3")
                    ? Color.FromRgb(14, 116, 144)
                    : set.BarTypeName.Contains("4")
                        ? Color.FromRgb(217, 119, 6)
                        : Color.FromRgb(124, 58, 237);

                var pen = new Pen(new SolidColorBrush(color), 1.6);
                foreach (PedestalLrbSegment seg in set.Segments)
                {
                    var p0 = new Point(cx + seg.Start.X_mm * scale, cy - seg.Start.Y_mm * scale);
                    var p1 = new Point(cx + seg.End.X_mm * scale, cy - seg.End.Y_mm * scale);
                    dc.DrawLine(pen, p0, p1);
                }
            }
            else
            {
                var barColor = set.BarTypeName.Contains("1")
                    ? Color.FromRgb(220, 38, 38)
                    : Color.FromRgb(37, 99, 235);
                var pen = new Pen(new SolidColorBrush(barColor), 1.4);

                for (int i = 0; i < set.Quantity; i++)
                {
                    double t = set.Quantity > 1 ? (double)i / (set.Quantity - 1) : 0.0;
                    double dx = set.Normal.X * set.ArrayLength_mm * t;
                    double dy = set.Normal.Y * set.ArrayLength_mm * t;

                    PedestalLrbSegment topSeg = set.Segments[Math.Min(1, set.Segments.Count - 1)];
                    var p0 = new Point(cx + (topSeg.Start.X_mm + dx) * scale, cy - (topSeg.Start.Y_mm + dy) * scale);
                    var p1 = new Point(cx + (topSeg.End.X_mm + dx) * scale, cy - (topSeg.End.Y_mm + dy) * scale);
                    dc.DrawLine(pen, p0, p1);
                }
            }
        }
    }

    private static void DrawElevationView(DrawingContext dc, Rect rect, PedestalLrbPlan plan)
    {
        DrawTitle(dc, rect, "Potongan (X–Z & Embedment Pierhead)");

        double innerTop = rect.Top + 22;
        double availW = rect.Width - 20;
        double availH = rect.Height - 32;
        if (availW <= 10 || availH <= 10) return;

        double minZ = -560.0;
        double maxZ = plan.Geometry.HeightZ_mm + 40.0;
        foreach (PedestalLrbBarSetPlan set in plan.BarSets)
        {
            foreach (PedestalLrbSegment seg in set.Segments)
            {
                minZ = Math.Min(minZ, Math.Min(seg.Start.Z_mm, seg.End.Z_mm) - 30.0);
                maxZ = Math.Max(maxZ, Math.Max(seg.Start.Z_mm, seg.End.Z_mm) + 30.0);
            }
        }

        double totalZ = maxZ - minZ;
        double lx = plan.Geometry.LengthX_mm;
        double scale = Math.Min(availW / (lx * 1.2), availH / totalZ) * 0.90;
        double cx = rect.Left + rect.Width * 0.5;
        double baseY = innerTop + availH * (maxZ / totalZ);

        // Pierhead reference zone below Z=0
        var pierheadPen = new Pen(new SolidColorBrush(Color.FromRgb(148, 163, 184)), 1.0)
        {
            DashStyle = DashStyles.Dash
        };
        double phW = lx * 1.15 * scale;
        dc.DrawLine(pierheadPen, new Point(cx - phW * 0.5, baseY), new Point(cx + phW * 0.5, baseY));

        // Pedestal concrete block (0 .. HeightZ)
        double pw = lx * scale;
        double ph = plan.Geometry.HeightZ_mm * scale;
        var concretePen = new Pen(new SolidColorBrush(Color.FromRgb(71, 85, 105)), 1.6);
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(226, 232, 240)), concretePen,
            new Rect(cx - pw * 0.5, baseY - ph, pw, ph));

        foreach (PedestalLrbBarSetPlan set in plan.BarSets)
        {
            if (set.Segments.Count == 0) continue;

            if (set.IsStirrupTie)
            {
                var color = set.BarTypeName.Contains("3")
                    ? Color.FromRgb(14, 116, 144)
                    : set.BarTypeName.Contains("4")
                        ? Color.FromRgb(217, 119, 6)
                        : Color.FromRgb(124, 58, 237);
                var pen = new Pen(new SolidColorBrush(color), 1.8);

                double xMin = set.Segments.Min(s => Math.Min(s.Start.X_mm, s.End.X_mm));
                double xMax = set.Segments.Max(s => Math.Max(s.Start.X_mm, s.End.X_mm));
                double z0 = set.Segments[0].Start.Z_mm;

                for (int i = 0; i < set.Quantity; i++)
                {
                    double z = z0 + i * set.Spacing_mm;
                    double py = baseY - z * scale;
                    dc.DrawLine(pen, new Point(cx + xMin * scale, py), new Point(cx + xMax * scale, py));
                }
            }
            else if (Math.Abs(set.Normal.Y) > 0.5) // B2 spans X
            {
                var pen = new Pen(new SolidColorBrush(Color.FromRgb(37, 99, 235)), 1.6);
                foreach (PedestalLrbSegment seg in set.Segments)
                {
                    dc.DrawLine(pen,
                        new Point(cx + seg.Start.X_mm * scale, baseY - seg.Start.Z_mm * scale),
                        new Point(cx + seg.End.X_mm * scale, baseY - seg.End.Z_mm * scale));
                }
            }
            else // B1 LRB distributed along X
            {
                var pen = new Pen(new SolidColorBrush(Color.FromRgb(220, 38, 38)), 1.4);
                for (int i = 0; i < set.Quantity; i++)
                {
                    double t = set.Quantity > 1 ? (double)i / (set.Quantity - 1) : 0.0;
                    double dx = set.Normal.X * set.ArrayLength_mm * t;
                    PedestalLrbSegment leg = set.Segments[0];
                    dc.DrawLine(pen,
                        new Point(cx + (leg.Start.X_mm + dx) * scale, baseY - leg.Start.Z_mm * scale),
                        new Point(cx + (leg.End.X_mm + dx) * scale, baseY - leg.End.Z_mm * scale));
                }
            }
        }
    }

    private static void DrawTitle(DrawingContext dc, Rect rect, string title)
    {
        var ft = new FormattedText(
            title,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            new Typeface("Segoe UI"),
            12,
            new SolidColorBrush(Color.FromRgb(30, 41, 59)),
            1.0);
        dc.DrawText(ft, new Point(rect.Left + 4, rect.Top + 2));
    }
}
