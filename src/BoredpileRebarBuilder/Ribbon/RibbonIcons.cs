using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BoredpileRebarBuilder.Ribbon;

/// <summary>
/// Renders every ribbon icon programmatically so the add-in ships without external image assets.
/// All icons are drawn on a 32x32 design grid so the 16px and 32px variants stay visually
/// consistent, using the same cohesive plate palette (#11629F → #0B3F6B).
/// </summary>
public static class RibbonIcons
{
    // Shared plate palette so every ribbon icon belongs to one visual family.
    private static readonly Color PlateTop = Color.FromRgb(0x11, 0x62, 0x9F);
    private static readonly Color PlateBottom = Color.FromRgb(0x0B, 0x3F, 0x6B);

    /// <summary>
    /// Group icon for the "Fondasi" pulldown: a pilecap slab over a bored pile shaft,
    /// with the rebar cage and pile cap mats readable at 16px.
    /// </summary>
    public static BitmapSource CreateFoundationGroupIcon(int size)
    {
        bool detailed = size >= 24;
        double u = size / 32.0;

        var visual = new DrawingVisual();

        using (DrawingContext dc = visual.RenderOpen())
        {
            DrawPlate(dc, size, u);

            // Pilecap slab (top) + bored pile shaft (below).
            var concrete = new SolidColorBrush(Color.FromRgb(0xE8, 0xEF, 0xF6));
            concrete.Freeze();

            var outline = new Pen(new SolidColorBrush(Color.FromRgb(0xD3, 0xE4, 0xF3)), Math.Max(1.0, 0.9 * u));
            outline.Freeze();

            double capX = detailed ? 5.5 * u : 4.5 * u;
            double capY = detailed ? 7.0 * u : 6.5 * u;
            double capW = size - (capX * 2.0);
            double capH = (detailed ? 7.0 : 7.5) * u;

            dc.DrawRectangle(concrete, outline, new Rect(capX, capY, capW, capH));

            // Bored pile shaft sitting under the cap centre.
            double shaftW = (detailed ? 11.0 : 12.0) * u;
            double shaftX = (size - shaftW) * 0.5;
            double shaftY = capY + capH;
            double shaftH = size - shaftY - ((detailed ? 4.5 : 4.0) * u);

            dc.DrawRectangle(concrete, outline, new Rect(shaftX, shaftY, shaftW, shaftH));

            // Pilecap top & bottom mats in steel amber.
            var steel = new SolidColorBrush(Color.FromRgb(0xF2, 0xBE, 0x66));
            steel.Freeze();

            var steelPen = new Pen(steel, Math.Max(1.2, (detailed ? 1.7 : 2.0) * u))
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            steelPen.Freeze();

            double inset = (detailed ? 2.0 : 1.6) * u;

            dc.DrawLine(
                steelPen,
                new Point(capX + inset, capY + (capH * 0.30)),
                new Point(capX + capW - inset, capY + (capH * 0.30)));
            dc.DrawLine(
                steelPen,
                new Point(capX + inset, capY + (capH * 0.74)),
                new Point(capX + capW - inset, capY + (capH * 0.74)));

            // Pile spiral cage hint.
            if (detailed)
            {
                var cagePen = new Pen(new SolidColorBrush(Color.FromRgb(0x9E, 0xD8, 0xF5)), Math.Max(1.0, 0.85 * u))
                {
                    StartLineCap = PenLineCap.Round,
                    EndLineCap = PenLineCap.Round
                };
                cagePen.Freeze();

                double spiralY = shaftY + (shaftH * 0.45);
                dc.DrawLine(
                    cagePen,
                    new Point(shaftX + (1.8 * u), spiralY),
                    new Point(shaftX + shaftW - (1.8 * u), spiralY));
            }

            // Main longitudinal bars of the pile cage.
            var barBrush = new SolidColorBrush(Color.FromRgb(0xFB, 0xBF, 0x24));
            barBrush.Freeze();

            double barR = Math.Max(0.9, 0.95 * u);
            if (detailed)
            {
                dc.DrawEllipse(barBrush, null, new Point(shaftX + (3.0 * u), shaftY + (shaftH * 0.24)), barR, barR);
                dc.DrawEllipse(barBrush, null, new Point(shaftX + (shaftW * 0.5), shaftY + (shaftH * 0.24)), barR, barR);
                dc.DrawEllipse(barBrush, null, new Point(shaftX + shaftW - (3.0 * u), shaftY + (shaftH * 0.24)), barR, barR);
            }
            else
            {
                dc.DrawEllipse(barBrush, null, new Point(shaftX + (shaftW * 0.28), shaftY + (shaftH * 0.26)), barR, barR);
                dc.DrawEllipse(barBrush, null, new Point(shaftX + (shaftW * 0.72), shaftY + (shaftH * 0.26)), barR, barR);
            }
        }

        return Render(visual, size);
    }

    /// <summary>
    /// Group icon for the "Struktur Atas" pulldown: a pier column rising into a
    /// pierhead with a pedestal LRB bearing block, all in the shared plate palette.
    /// </summary>
    public static BitmapSource CreateSuperstructureGroupIcon(int size)
    {
        bool detailed = size >= 24;
        double u = size / 32.0;

        var visual = new DrawingVisual();

        using (DrawingContext dc = visual.RenderOpen())
        {
            DrawPlate(dc, size, u);

            var concrete = new SolidColorBrush(Color.FromRgb(0xE8, 0xEF, 0xF6));
            concrete.Freeze();

            var outline = new Pen(new SolidColorBrush(Color.FromRgb(0xD3, 0xE4, 0xF3)), Math.Max(1.0, 0.9 * u));
            outline.Freeze();

            // Pierhead / cap beam across the top.
            double capY = detailed ? 6.0 * u : 5.5 * u;
            double capH = (detailed ? 6.0 : 6.5) * u;
            double capX = detailed ? 4.0 * u : 3.5 * u;
            double capW = size - (capX * 2.0);
            dc.DrawRectangle(concrete, outline, new Rect(capX, capY, capW, capH));

            // Pedestal LRB bearing block above the cap.
            double pedW = (detailed ? 8.0 : 9.0) * u;
            double pedX = (size - pedW) * 0.5;
            double pedY = detailed ? 3.0 * u : 2.8 * u;
            dc.DrawRectangle(concrete, outline, new Rect(pedX, pedY, pedW, capY - pedY));

            // Pier column shaft below the pierhead.
            double colW = (detailed ? 10.0 : 11.0) * u;
            double colX = (size - colW) * 0.5;
            double colY = capY + capH;
            double colH = size - colY - ((detailed ? 4.0 : 3.5) * u);
            dc.DrawRectangle(concrete, outline, new Rect(colX, colY, colW, colH));

            // Column U-hoop stirrup in light cyan.
            var hoop = new SolidColorBrush(Color.FromRgb(0x9E, 0xD8, 0xF5));
            hoop.Freeze();

            var hoopPen = new Pen(hoop, Math.Max(1.0, (detailed ? 0.9 : 1.1) * u));
            hoopPen.Freeze();

            double hInset = (detailed ? 1.8 : 2.0) * u;
            dc.DrawRectangle(
                null,
                hoopPen,
                new Rect(
                    colX + hInset,
                    colY + hInset,
                    colW - (2.0 * hInset),
                    Math.Max(1.0, colH - (2.0 * hInset))));

            // Pedestal U-bars anchored into the pierhead.
            var steel = new SolidColorBrush(Color.FromRgb(0xFB, 0xBF, 0x24));
            steel.Freeze();

            var steelPen = new Pen(steel, Math.Max(1.1, (detailed ? 1.5 : 1.8) * u))
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            steelPen.Freeze();

            double legLeft = pedX + (pedW * 0.26);
            double legRight = pedX + (pedW * 0.74);
            double legBottom = capY + (capH * 0.55);
            double legTop = pedY + (pedY * 0.35);

            dc.DrawLine(steelPen, new Point(legLeft, legBottom), new Point(legLeft, legTop));
            dc.DrawLine(steelPen, new Point(legLeft, legTop), new Point(legRight, legTop));
            dc.DrawLine(steelPen, new Point(legRight, legTop), new Point(legRight, legBottom));

            // Longitudinal column bars peeking out of the shaft.
            var barBrush = new SolidColorBrush(Color.FromRgb(0xFB, 0xBF, 0x24));
            barBrush.Freeze();

            double barR = Math.Max(0.9, 0.9 * u);
            double barY = colY + (colH * 0.30);
            if (detailed)
            {
                dc.DrawEllipse(barBrush, null, new Point(colX + (colW * 0.22), barY), barR, barR);
                dc.DrawEllipse(barBrush, null, new Point(colX + (colW * 0.50), barY), barR, barR);
                dc.DrawEllipse(barBrush, null, new Point(colX + (colW * 0.78), barY), barR, barR);
            }
            else
            {
                dc.DrawEllipse(barBrush, null, new Point(colX + (colW * 0.30), barY), barR, barR);
                dc.DrawEllipse(barBrush, null, new Point(colX + (colW * 0.70), barY), barR, barR);
            }
        }

        return Render(visual, size);
    }

    public static BitmapSource CreateBoredpileIcon(int size)
    {
        var visual = new DrawingVisual();
        using (DrawingContext dc = visual.RenderOpen())
        {
            double s = size;
            double c = s * 0.5;
            double outerR = s * 0.44;
            double spiralR = s * 0.31;
            double mainRingR = s * 0.25;
            double dotR = Math.Max(1.1, s * 0.055);

            // Concrete pile circle
            var concreteFill = new SolidColorBrush(Color.FromRgb(235, 240, 245));
            var concreteBorder = new Pen(new SolidColorBrush(Color.FromRgb(71, 85, 105)), Math.Max(1.0, s * 0.06));
            dc.DrawEllipse(concreteFill, concreteBorder, new Point(c, c), outerR, outerR);

            // Spiral confinement ring motif
            var spiralPen = new Pen(new SolidColorBrush(Color.FromRgb(14, 116, 144)), Math.Max(1.0, s * 0.065));
            dc.DrawEllipse(null, spiralPen, new Point(c, c), spiralR, spiralR);

            // Inner spiral / stiffener accent arc
            var accentPen = new Pen(new SolidColorBrush(Color.FromRgb(245, 158, 11)), Math.Max(0.9, s * 0.05));
            dc.DrawEllipse(null, accentPen, new Point(c, c), spiralR * 0.72, spiralR * 0.72);

            // Longitudinal rebar dots around the cage
            var barBrush = new SolidColorBrush(Color.FromRgb(220, 38, 38));
            const int dotCount = 8;
            for (int i = 0; i < dotCount; i++)
            {
                double ang = (2.0 * Math.PI * i) / dotCount;
                double x = c + mainRingR * Math.Cos(ang);
                double y = c + mainRingR * Math.Sin(ang);
                dc.DrawEllipse(barBrush, null, new Point(x, y), dotR, dotR);
            }
        }

        return Render(visual, size);
    }

    public static BitmapSource CreatePilecapIcon(int size)
    {
        var visual = new DrawingVisual();
        using (DrawingContext dc = visual.RenderOpen())
        {
            double s = size;
            double x0 = s * 0.09;
            double y0 = s * 0.19;
            double w = s * 0.82;
            double h = s * 0.62;

            // Concrete pilecap rectangle
            var concreteFill = new SolidColorBrush(Color.FromRgb(235, 240, 245));
            var concreteBorder = new Pen(new SolidColorBrush(Color.FromRgb(71, 85, 105)), Math.Max(1.0, s * 0.06));
            dc.DrawRectangle(concreteFill, concreteBorder, new Rect(x0, y0, w, h));

            double leftX = x0 + s * 0.08;
            double rightX = x0 + w - s * 0.08;
            double topY = y0 + s * 0.11;
            double botY = y0 + h - s * 0.11;

            // Vertical shear ties (C6) spanning between top and bottom mats
            var tiePen = new Pen(new SolidColorBrush(Color.FromRgb(2, 132, 199)), Math.Max(0.9, s * 0.05));
            double[] tieXs =
            {
                leftX + (rightX - leftX) * 0.18,
                leftX + (rightX - leftX) * 0.50,
                leftX + (rightX - leftX) * 0.82
            };
            foreach (double tx in tieXs)
            {
                dc.DrawLine(tiePen, new Point(tx, topY), new Point(tx, botY));
            }

            // Support chair / cakar ayam (C7) motif in amber
            var chairPen = new Pen(new SolidColorBrush(Color.FromRgb(245, 158, 11)), Math.Max(1.0, s * 0.06));
            double cL = leftX + (rightX - leftX) * 0.30;
            double cR = leftX + (rightX - leftX) * 0.70;
            double cFoot = s * 0.06;
            dc.DrawLine(chairPen, new Point(cL - cFoot, botY), new Point(cL, botY));
            dc.DrawLine(chairPen, new Point(cL, botY), new Point(cL, topY + s * 0.04));
            dc.DrawLine(chairPen, new Point(cL, topY + s * 0.04), new Point(cR, topY + s * 0.04));
            dc.DrawLine(chairPen, new Point(cR, topY + s * 0.04), new Point(cR, botY));
            dc.DrawLine(chairPen, new Point(cR, botY), new Point(cR + cFoot, botY));

            // Top mat rebar (C1/C2) in teal
            var topPen = new Pen(new SolidColorBrush(Color.FromRgb(14, 116, 144)), Math.Max(1.0, s * 0.065));
            dc.DrawLine(topPen, new Point(leftX, topY), new Point(rightX, topY));

            // Bottom mat rebar (C3/C4) in red
            var botPen = new Pen(new SolidColorBrush(Color.FromRgb(220, 38, 38)), Math.Max(1.1, s * 0.075));
            dc.DrawLine(botPen, new Point(leftX, botY), new Point(rightX, botY));

            // Cross-bar dots on top & bottom mats
            double dotR = Math.Max(0.9, s * 0.045);
            var topDotBrush = new SolidColorBrush(Color.FromRgb(14, 116, 144));
            var botDotBrush = new SolidColorBrush(Color.FromRgb(220, 38, 38));
            for (int i = 0; i < 4; i++)
            {
                double dx = leftX + (rightX - leftX) * (i / 3.0);
                dc.DrawEllipse(topDotBrush, null, new Point(dx, topY), dotR, dotR);
                dc.DrawEllipse(botDotBrush, null, new Point(dx, botY), dotR, dotR);
            }
        }

        return Render(visual, size);
    }

    public static BitmapSource CreateColumnIcon(int size)
    {
        var visual = new DrawingVisual();
        using (DrawingContext dc = visual.RenderOpen())
        {
            double s = size;
            double x0 = s * 0.14;
            double y0 = s * 0.10;
            double w = s * 0.72;
            double h = s * 0.80;
            double outerCornerR = s * 0.10;

            // Concrete column cross-section (rounded rectangle)
            var concreteFill = new SolidColorBrush(Color.FromRgb(235, 240, 245));
            var concreteBorder = new Pen(new SolidColorBrush(Color.FromRgb(71, 85, 105)), Math.Max(1.0, s * 0.06));
            dc.DrawRoundedRectangle(concreteFill, concreteBorder, new Rect(x0, y0, w, h), outerCornerR, outerCornerR);

            // Inner U-hoop stirrup (P3) in teal
            double inset = s * 0.10;
            double hx = x0 + inset;
            double hy = y0 + inset;
            double hw = w - 2.0 * inset;
            double hh = h - 2.0 * inset;
            double hoopCornerR = Math.Max(1.0, outerCornerR * 0.65);
            var hoopPen = new Pen(new SolidColorBrush(Color.FromRgb(14, 116, 144)), Math.Max(1.0, s * 0.06));
            dc.DrawRoundedRectangle(null, hoopPen, new Rect(hx, hy, hw, hh), hoopCornerR, hoopCornerR);

            // Cross-ties (P4 / P5) in amber
            var tiePen = new Pen(new SolidColorBrush(Color.FromRgb(245, 158, 11)), Math.Max(0.9, s * 0.045));
            double midX = hx + hw * 0.5;
            double midY = hy + hh * 0.5;
            dc.DrawLine(tiePen, new Point(hx, midY), new Point(hx + hw, midY));
            dc.DrawLine(tiePen, new Point(midX, hy), new Point(midX, hy + hh));

            // Longitudinal rebar dots (P1 / P2) around perimeter in red
            var barBrush = new SolidColorBrush(Color.FromRgb(220, 38, 38));
            double dotR = Math.Max(1.0, s * 0.05);
            double[] xs = { hx + hw * 0.12, midX, hx + hw * 0.88 };
            double[] ys = { hy + hh * 0.12, midY, hy + hh * 0.88 };

            foreach (double bx in xs)
            {
                dc.DrawEllipse(barBrush, null, new Point(bx, hy), dotR, dotR);
                dc.DrawEllipse(barBrush, null, new Point(bx, hy + hh), dotR, dotR);
            }
            dc.DrawEllipse(barBrush, null, new Point(hx, midY), dotR, dotR);
            dc.DrawEllipse(barBrush, null, new Point(hx + hw, midY), dotR, dotR);
        }

        return Render(visual, size);
    }

    public static BitmapSource CreatePierheadIcon(int size)
    {
        var visual = new DrawingVisual();
        using (DrawingContext dc = visual.RenderOpen())
        {
            double s = size;

            // Trapezoidal pierhead silhouette with haunch
            var concreteFill = new SolidColorBrush(Color.FromRgb(235, 240, 245));
            var concreteBorder = new Pen(new SolidColorBrush(Color.FromRgb(71, 85, 105)), Math.Max(1.0, s * 0.055));

            var geo = new StreamGeometry();
            using (StreamGeometryContext ctx = geo.Open())
            {
                ctx.BeginFigure(new Point(s * 0.12, s * 0.16), true, true);
                ctx.LineTo(new Point(s * 0.88, s * 0.16), true, false); // top
                ctx.LineTo(new Point(s * 0.92, s * 0.42), true, false); // mid-haunch right
                ctx.LineTo(new Point(s * 0.68, s * 0.84), true, false); // bot right
                ctx.LineTo(new Point(s * 0.32, s * 0.84), true, false); // bot left
                ctx.LineTo(new Point(s * 0.08, s * 0.42), true, false); // mid-haunch left
            }
            geo.Freeze();
            dc.DrawGeometry(concreteFill, concreteBorder, geo);

            // Diagonal varying haunch stirrups (H1-2b / H6-1) in teal & amber
            var stirrupPen = new Pen(new SolidColorBrush(Color.FromRgb(14, 116, 144)), Math.Max(0.9, s * 0.05));
            dc.DrawLine(stirrupPen, new Point(s * 0.22, s * 0.24), new Point(s * 0.22, s * 0.56));
            dc.DrawLine(stirrupPen, new Point(s * 0.38, s * 0.24), new Point(s * 0.38, s * 0.76));
            dc.DrawLine(stirrupPen, new Point(s * 0.62, s * 0.24), new Point(s * 0.62, s * 0.76));
            dc.DrawLine(stirrupPen, new Point(s * 0.78, s * 0.24), new Point(s * 0.78, s * 0.56));

            var haunchPen = new Pen(new SolidColorBrush(Color.FromRgb(245, 158, 11)), Math.Max(0.9, s * 0.05));
            dc.DrawLine(haunchPen, new Point(s * 0.15, s * 0.42), new Point(s * 0.34, s * 0.77));
            dc.DrawLine(haunchPen, new Point(s * 0.85, s * 0.42), new Point(s * 0.66, s * 0.77));

            // Top D32 longitudinal tension bars (H2-1) in red
            var topPen = new Pen(new SolidColorBrush(Color.FromRgb(220, 38, 38)), Math.Max(1.1, s * 0.065));
            dc.DrawLine(topPen, new Point(s * 0.17, s * 0.24), new Point(s * 0.83, s * 0.24));

            var dotBrush = new SolidColorBrush(Color.FromRgb(220, 38, 38));
            double dotR = Math.Max(0.9, s * 0.045);
            dc.DrawEllipse(dotBrush, null, new Point(s * 0.17, s * 0.24), dotR, dotR);
            dc.DrawEllipse(dotBrush, null, new Point(s * 0.50, s * 0.24), dotR, dotR);
            dc.DrawEllipse(dotBrush, null, new Point(s * 0.83, s * 0.24), dotR, dotR);
        }

        return Render(visual, size);
    }

    public static BitmapSource CreatePedestalLrbIcon(int size)
    {
        var visual = new DrawingVisual();
        using (DrawingContext dc = visual.RenderOpen())
        {
            double s = size;

            // Pedestal block
            var concreteFill = new SolidColorBrush(Color.FromRgb(235, 240, 245));
            var concreteBorder = new Pen(new SolidColorBrush(Color.FromRgb(71, 85, 105)), Math.Max(1.0, s * 0.055));
            dc.DrawRectangle(concreteFill, concreteBorder, new Rect(s * 0.14, s * 0.16, s * 0.72, s * 0.36));

            // Inverted U-bars (B1 LRB / B2) extending down into pierhead
            var uPen = new Pen(new SolidColorBrush(Color.FromRgb(220, 38, 38)), Math.Max(1.0, s * 0.055));
            dc.DrawLine(uPen, new Point(s * 0.24, s * 0.86), new Point(s * 0.24, s * 0.24));
            dc.DrawLine(uPen, new Point(s * 0.24, s * 0.24), new Point(s * 0.76, s * 0.24));
            dc.DrawLine(uPen, new Point(s * 0.76, s * 0.24), new Point(s * 0.76, s * 0.86));
            dc.DrawLine(uPen, new Point(s * 0.42, s * 0.86), new Point(s * 0.42, s * 0.24));
            dc.DrawLine(uPen, new Point(s * 0.58, s * 0.86), new Point(s * 0.58, s * 0.24));

            // Horizontal stirrups (B3 / B4 / B5)
            var tiePen = new Pen(new SolidColorBrush(Color.FromRgb(14, 116, 144)), Math.Max(0.9, s * 0.055));
            dc.DrawLine(tiePen, new Point(s * 0.18, s * 0.34), new Point(s * 0.82, s * 0.34));
            dc.DrawLine(tiePen, new Point(s * 0.18, s * 0.44), new Point(s * 0.82, s * 0.44));
        }

        return Render(visual, size);
    }

    /// <summary>
    /// Renders a crisp rebar-bundle + tag-badge icon at the requested pixel size.
    /// Drawn on a 32x32 design grid so the 32px and 16px variants stay visually consistent.
    /// </summary>
    public static BitmapSource CreateAutoTagIcon(int size)
    {
        bool detailed = size >= 24;
        double u = size / 32.0;

        DrawingVisual visual = new();

        using (DrawingContext dc = visual.RenderOpen())
        {
            DrawPlate(dc, size, u);

            // Rebar bundle.
            SolidColorBrush steel = new(Color.FromRgb(0xF2, 0xBE, 0x66));
            steel.Freeze();

            Pen steelPen = new(steel, Math.Max(1.5, 2.6 * u))
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            steelPen.Freeze();

            // The 16px variant uses two thicker bars so it stays legible when scaled down.
            double[] barXs = detailed ? [7.0, 11.5, 16.0] : [9.0, 15.0];
            double barTop = 5.0;
            double barBottom = detailed ? 19.5 : 18.5;

            foreach (double x in barXs)
            {
                dc.DrawLine(
                    steelPen,
                    new Point(x * u, barTop * u),
                    new Point(x * u, barBottom * u));
            }

            // White tag badge overlapping the bundle.
            SolidColorBrush badge = new(Colors.White);
            badge.Freeze();

            Rect badgeRect = detailed
                ? new Rect(16.0 * u, 16.0 * u, 12.5 * u, 9.5 * u)
                : new Rect(17.0 * u, 15.5 * u, 12.0 * u, 10.0 * u);

            double badgeRadius = (detailed ? 2.0 : 1.8) * u;
            dc.DrawRoundedRectangle(badge, null, badgeRect, badgeRadius, badgeRadius);

            // Tag content: anchor dot plus text lines.
            SolidColorBrush ink = new(Color.FromRgb(0x0E, 0x4F, 0x86));
            ink.Freeze();

            if (detailed)
            {
                dc.DrawEllipse(ink, null, new Point(19.4 * u, 20.9 * u), 1.15 * u, 1.15 * u);

                Pen inkPen = new(ink, Math.Max(1.0, 1.05 * u))
                {
                    StartLineCap = PenLineCap.Round,
                    EndLineCap = PenLineCap.Round
                };
                inkPen.Freeze();

                dc.DrawLine(inkPen, new Point(21.6 * u, 19.6 * u), new Point(26.6 * u, 19.6 * u));
                dc.DrawLine(inkPen, new Point(21.6 * u, 22.1 * u), new Point(25.0 * u, 22.1 * u));
            }
            else
            {
                dc.DrawEllipse(ink, null, new Point(20.0 * u, 20.4 * u), Math.Max(0.75, 1.1 * u), Math.Max(0.75, 1.1 * u));

                Pen inkPen = new(ink, Math.Max(1.0, 0.95 * u))
                {
                    StartLineCap = PenLineCap.Round,
                    EndLineCap = PenLineCap.Round
                };
                inkPen.Freeze();

                dc.DrawLine(inkPen, new Point(22.2 * u, 20.4 * u), new Point(26.6 * u, 20.4 * u));
            }
        }

        return Render(visual, size);
    }

    /// <summary>
    /// Renders a teal drawing-sheet icon with a 2x2 view-grid motif (one accent tile for the
    /// 3D isometric view). Drawn on a 32x32 design grid for crisp 16px and 32px variants.
    /// </summary>
    public static BitmapSource CreateViewGeneratorIcon(int size)
    {
        bool detailed = size >= 24;
        double u = size / 32.0;

        DrawingVisual visual = new();

        using (DrawingContext dc = visual.RenderOpen())
        {
            // Rounded teal-to-blue plate background, matching the tag button family.
            LinearGradientBrush plate = new(
                Color.FromRgb(0x13, 0x8E, 0x9E),
                Color.FromRgb(0x0B, 0x46, 0x6B),
                new Point(0, 0),
                new Point(1, 1));
            plate.Freeze();

            dc.DrawRoundedRectangle(
                plate,
                null,
                new Rect(0.5, 0.5, size - 1.0, size - 1.0),
                4.5 * u,
                4.5 * u);

            // Drawing sheet.
            Rect sheet = detailed
                ? new Rect(6.0 * u, 6.0 * u, 20.0 * u, 20.0 * u)
                : new Rect(4.5 * u, 4.5 * u, 23.0 * u, 23.0 * u);

            SolidColorBrush paper = new(Color.FromRgb(0xF5, 0xFB, 0xFD));
            paper.Freeze();

            double sheetRadius = (detailed ? 2.6 : 2.2) * u;
            dc.DrawRoundedRectangle(paper, null, sheet, sheetRadius, sheetRadius);

            // View tiles.
            SolidColorBrush tileFill = new(Color.FromRgb(0xD3, 0xE9, 0xF3));
            tileFill.Freeze();

            SolidColorBrush accent = new(Color.FromRgb(0x0F, 0x6E, 0x93));
            accent.Freeze();

            Pen tileBorder = new(new SolidColorBrush(Color.FromRgb(0x2C, 0x7C, 0xA4)), Math.Max(1.0, 0.85 * u));
            tileBorder.Freeze();

            Pen contentLine = new(new SolidColorBrush(Color.FromRgb(0x3A, 0x86, 0xAB)), Math.Max(1.0, 0.8 * u))
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            contentLine.Freeze();

            Pen accentDetail = new(Brushes.White, Math.Max(1.0, 0.9 * u))
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            accentDetail.Freeze();

            double pad = (detailed ? 2.7 : 2.6) * u;
            double gap = (detailed ? 1.5 : 2.0) * u;
            double tileWidth = (sheet.Width - (pad * 2.0) - gap) * 0.5;
            double tileHeight = (sheet.Height - (pad * 2.0) - gap) * 0.5;
            double x0 = sheet.X + pad;
            double y0 = sheet.Y + pad;
            double tileRadius = Math.Max(0.6, 0.9 * u);

            for (int row = 0; row < 2; row++)
            {
                for (int column = 0; column < 2; column++)
                {
                    Rect tile = new(
                        x0 + (column * (tileWidth + gap)),
                        y0 + (row * (tileHeight + gap)),
                        tileWidth,
                        tileHeight);

                    bool isThreeDTile = row == 0 && column == 1;
                    dc.DrawRoundedRectangle(isThreeDTile ? accent : tileFill, tileBorder, tile, tileRadius, tileRadius);

                    if (!detailed)
                    {
                        continue;
                    }

                    if (isThreeDTile)
                    {
                        // Minimal isometric corner marking the 3D view.
                        dc.DrawLine(
                            accentDetail,
                            new Point(tile.X + (tile.Width * 0.26), tile.Y + (tile.Height * 0.72)),
                            new Point(tile.X + (tile.Width * 0.5), tile.Y + (tile.Height * 0.5)));
                        dc.DrawLine(
                            accentDetail,
                            new Point(tile.X + (tile.Width * 0.5), tile.Y + (tile.Height * 0.5)),
                            new Point(tile.X + (tile.Width * 0.74), tile.Y + (tile.Height * 0.24)));
                    }
                    else
                    {
                        // Two short content lines suggesting drawings on the sheet.
                        double inset = tile.Width * 0.22;
                        dc.DrawLine(
                            contentLine,
                            new Point(tile.X + inset, tile.Y + (tile.Height * 0.38)),
                            new Point(tile.Right - inset, tile.Y + (tile.Height * 0.38)));
                        dc.DrawLine(
                            contentLine,
                            new Point(tile.X + inset, tile.Y + (tile.Height * 0.66)),
                            new Point(tile.Right - (inset * 1.9), tile.Y + (tile.Height * 0.66)));
                    }
                }
            }
        }

        return Render(visual, size);
    }

    /// <summary>
    /// Renders a slate-indigo schedule-table icon: a grid sheet with a header band and a bent
    /// rebar accent. Drawn on a 32x32 design grid for crisp 16px and 32px variants.
    /// </summary>
    public static BitmapSource CreateScheduleIcon(int size)
    {
        bool detailed = size >= 24;
        double u = size / 32.0;

        DrawingVisual visual = new();

        using (DrawingContext dc = visual.RenderOpen())
        {
            // Slate / indigo plate, one shade deeper than the tag and view buttons.
            LinearGradientBrush plate = new(
                Color.FromRgb(0x4B, 0x5A, 0x8C),
                Color.FromRgb(0x1F, 0x27, 0x47),
                new Point(0, 0),
                new Point(1, 1));
            plate.Freeze();

            dc.DrawRoundedRectangle(
                plate,
                null,
                new Rect(0.5, 0.5, size - 1.0, size - 1.0),
                4.5 * u,
                4.5 * u);

            // Schedule sheet.
            Rect sheet = detailed
                ? new Rect(5.0 * u, 4.5 * u, 22.0 * u, 23.0 * u)
                : new Rect(4.0 * u, 4.0 * u, 24.0 * u, 24.0 * u);

            SolidColorBrush paper = new(Color.FromRgb(0xF7, 0xF9, 0xFD));
            paper.Freeze();

            double sheetRadius = (detailed ? 2.2 : 2.0) * u;
            dc.DrawRoundedRectangle(paper, null, sheet, sheetRadius, sheetRadius);

            // Header band, clipped to the rounded sheet corners.
            SolidColorBrush header = new(Color.FromRgb(0x3E, 0x4C, 0x7C));
            header.Freeze();

            double bandHeight = (detailed ? 4.4 : 5.2) * u;

            dc.PushClip(new RectangleGeometry(sheet, sheetRadius, sheetRadius));
            dc.DrawRectangle(header, null, new Rect(sheet.X, sheet.Y, sheet.Width, bandHeight));
            dc.Pop();

            // Amber bent-rebar accent.
            SolidColorBrush accent = new(Color.FromRgb(0xE3, 0xA0, 0x45));
            accent.Freeze();

            Pen accentPen = new(accent, Math.Max(1.3, 1.7 * u))
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            accentPen.Freeze();

            Pen gridPen = new(
                new SolidColorBrush(Color.FromRgb(0xAE, 0xBB, 0xD5)),
                Math.Max(1.0, 0.65 * u));
            gridPen.Freeze();

            if (detailed)
            {
                SolidColorBrush chip = new(Color.FromRgb(0xE9, 0xEE, 0xF9));
                chip.Freeze();

                Rect chipRect = new(
                    sheet.X + (1.1 * u),
                    sheet.Bottom - (6.4 * u),
                    sheet.Width - (2.2 * u),
                    5.2 * u);

                dc.DrawRoundedRectangle(chip, null, chipRect, 1.2 * u, 1.2 * u);

                // Header row plus three body rows.
                double gridTop = sheet.Y + bandHeight;
                double gridBottom = chipRect.Y - (0.9 * u);
                double left = sheet.X + (1.1 * u);
                double right = sheet.Right - (1.1 * u);
                double rowStep = (gridBottom - gridTop) / 3.0;

                for (int i = 1; i < 3; i++)
                {
                    double y = gridTop + (rowStep * i);
                    dc.DrawLine(gridPen, new Point(left, y), new Point(right, y));
                }

                double columnX = left + ((right - left) * 0.34);
                dc.DrawLine(gridPen, new Point(columnX, gridTop), new Point(columnX, gridBottom));

                // Bent bar with a 90° hook inside the footer chip.
                double barY = chipRect.Bottom - (1.5 * u);
                double bendX = chipRect.Right - (3.2 * u);
                double bendTop = chipRect.Y + (1.5 * u);

                dc.DrawLine(accentPen, new Point(chipRect.X + (1.6 * u), barY), new Point(bendX, barY));
                dc.DrawLine(accentPen, new Point(bendX, barY), new Point(bendX, bendTop));
                dc.DrawLine(accentPen, new Point(bendX, bendTop), new Point(bendX - (2.0 * u), bendTop));
            }
            else
            {
                // Small variant: one body line plus a bold bent bar.
                double left = sheet.X + (1.6 * u);
                double right = sheet.Right - (1.6 * u);

                dc.DrawLine(
                    gridPen,
                    new Point(left, sheet.Y + bandHeight + (3.2 * u)),
                    new Point(right, sheet.Y + bandHeight + (3.2 * u)));

                double barY = sheet.Bottom - (2.4 * u);
                double bendX = sheet.Right - (4.4 * u);
                double bendTop = sheet.Bottom - (6.6 * u);

                dc.DrawLine(accentPen, new Point(left + (0.6 * u), barY), new Point(bendX, barY));
                dc.DrawLine(accentPen, new Point(bendX, barY), new Point(bendX, bendTop));
                dc.DrawLine(accentPen, new Point(bendX, bendTop), new Point(bendX - (2.6 * u), bendTop));
            }
        }

        return Render(visual, size);
    }

    /// <summary>Draws the shared rounded ribbon plate background.</summary>
    private static void DrawPlate(DrawingContext dc, int size, double u)
    {
        LinearGradientBrush plate = new(
            PlateTop,
            PlateBottom,
            new Point(0, 0),
            new Point(1, 1));
        plate.Freeze();

        dc.DrawRoundedRectangle(
            plate,
            null,
            new Rect(0.5, 0.5, size - 1.0, size - 1.0),
            4.5 * u,
            4.5 * u);
    }

    private static BitmapSource Render(DrawingVisual visual, int size)
    {
        RenderTargetBitmap bitmap = new(size, size, 96.0, 96.0, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }
}
