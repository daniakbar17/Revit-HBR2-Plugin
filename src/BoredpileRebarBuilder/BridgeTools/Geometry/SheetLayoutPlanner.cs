namespace BoredpileRebarBuilder.BridgeTools.Geometry;

/// <summary>
/// Pure 2D shelf-packing planner for placing Revit viewports neatly on a sheet
/// (top-to-bottom, left-to-right) without overlapping.
/// All coordinates and sizes are in sheet feet.
/// </summary>
public static class SheetLayoutPlanner
{
    public readonly record struct ViewportSize(double Width, double Height);

    public readonly record struct SheetArea(double MinX, double MinY, double MaxX, double MaxY)
    {
        public double Width => Math.Max(0.0, MaxX - MinX);
        public double Height => Math.Max(0.0, MaxY - MinY);
    }

    public readonly record struct ViewportPlacement(
        int Index,
        double CenterX,
        double CenterY,
        bool FitsInsideArea);

    public static List<ViewportPlacement> PlanShelfLayout(
        IReadOnlyList<ViewportSize> items,
        SheetArea usableArea,
        double gapFeet)
    {
        List<ViewportPlacement> placements = [];
        if (items is null || items.Count == 0)
        {
            return placements;
        }

        double gap = Math.Max(0.0, gapFeet);
        double cursorX = usableArea.MinX;
        double rowTopY = usableArea.MaxY;
        double rowHeight = 0.0;

        for (int i = 0; i < items.Count; i++)
        {
            double w = Math.Max(0.01, items[i].Width);
            double h = Math.Max(0.01, items[i].Height);

            bool startsRow = Math.Abs(cursorX - usableArea.MinX) < 1e-6;
            if (!startsRow && cursorX + w > usableArea.MaxX + 1e-6)
            {
                cursorX = usableArea.MinX;
                rowTopY -= rowHeight + gap;
                rowHeight = 0.0;
            }

            double centerX = cursorX + (w * 0.5);
            double centerY = rowTopY - (h * 0.5);

            bool fits =
                (cursorX + w <= usableArea.MaxX + 1e-6) &&
                (rowTopY - h >= usableArea.MinY - 1e-6);

            placements.Add(new ViewportPlacement(i, centerX, centerY, fits));

            cursorX += w + gap;
            if (h > rowHeight)
            {
                rowHeight = h;
            }
        }

        return placements;
    }
}
