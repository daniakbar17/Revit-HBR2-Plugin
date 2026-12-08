using Autodesk.Revit.DB;
using BoredpileRebarBuilder.BridgeTools.Geometry;
using BoredpileRebarBuilder.BridgeTools.Models;

namespace BoredpileRebarBuilder.BridgeTools.Services;

/// <summary>
/// Creates a Revit sheet and arranges generated views on it using a clean non-overlapping shelf layout.
/// </summary>
public sealed class SheetPlacementService
{
    private const double FeetPerMm = 1.0 / 304.8;

    public ViewSheet? CreateSheetAndPlaceViews(
        Document doc,
        IReadOnlyList<View> views,
        ViewGenerationOptions options,
        ViewGenerationResult result)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(views);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(result);

        if (!options.CreateSheet || views.Count == 0)
        {
            return null;
        }

        ElementId titleBlockId = options.TitleBlockTypeIdValue > 0
            ? new ElementId(options.TitleBlockTypeIdValue)
            : ElementId.InvalidElementId;

        ViewSheet sheet = ViewSheet.Create(doc, titleBlockId);
        sheet.SheetNumber = MakeUniqueSheetNumber(doc, options.SheetNumber);
        sheet.Name = string.IsNullOrWhiteSpace(options.SheetName)
            ? $"Detail {options.ViewPrefix}"
            : options.SheetName.Trim();

        doc.Regenerate();

        SheetLayoutPlanner.SheetArea usableArea = ComputeUsableSheetArea(doc, sheet);

        // Place all viewports initially at the center so we can measure their true outlines,
        // then reposition them cleanly in a single shelf layout pass.
        XYZ initialPoint = new(
            (usableArea.MinX + usableArea.MaxX) * 0.5,
            (usableArea.MinY + usableArea.MaxY) * 0.5,
            0.0);

        List<Viewport> placedViewports = [];
        List<SheetLayoutPlanner.ViewportSize> sizes = [];

        foreach (View view in views)
        {
            if (!Viewport.CanAddViewToSheet(doc, sheet.Id, view.Id))
            {
                result.Warnings.Add($"View '{view.Name}' tidak dapat dimasukkan ke sheet (mungkin sudah ada di sheet lain).");
                continue;
            }

            try
            {
                Viewport vp = Viewport.Create(doc, sheet.Id, view.Id, initialPoint);
                placedViewports.Add(vp);
            }
            catch (Exception ex)
            {
                result.Warnings.Add($"Gagal menempatkan view '{view.Name}' ke sheet: {ex.Message}");
            }
        }

        if (placedViewports.Count > 0)
        {
            doc.Regenerate();

            foreach (Viewport vp in placedViewports)
            {
                Outline outline = vp.GetBoxOutline();
                double width = Math.Max(0.05, outline.MaximumPoint.X - outline.MinimumPoint.X);
                double height = Math.Max(0.05, outline.MaximumPoint.Y - outline.MinimumPoint.Y);
                sizes.Add(new SheetLayoutPlanner.ViewportSize(width, height));
            }

            double gapFeet = 20.0 * FeetPerMm;
            List<SheetLayoutPlanner.ViewportPlacement> placements =
                SheetLayoutPlanner.PlanShelfLayout(sizes, usableArea, gapFeet);

            int overflowCount = 0;
            for (int i = 0; i < placements.Count; i++)
            {
                SheetLayoutPlanner.ViewportPlacement p = placements[i];
                Viewport vp = placedViewports[p.Index];
                vp.SetBoxCenter(new XYZ(p.CenterX, p.CenterY, 0.0));
                if (!p.FitsInsideArea)
                {
                    overflowCount++;
                }
            }

            if (overflowCount > 0)
            {
                result.Notes.Add(
                    $"{overflowCount} viewport melewati area gambar title block — coba perkecil skala view atau gunakan kertas lebih besar.");
            }
        }

        result.CreatedSheetIdValue = sheet.Id.Value;
        result.CreatedSheetNumber = sheet.SheetNumber;
        result.CreatedSheetName = sheet.Name;
        result.PlacedViewportCount = placedViewports.Count;

        return sheet;
    }

    private static SheetLayoutPlanner.SheetArea ComputeUsableSheetArea(Document doc, ViewSheet sheet)
    {
        BoundingBoxXYZ? tbBox = new FilteredElementCollector(doc, sheet.Id)
            .OfCategory(BuiltInCategory.OST_TitleBlocks)
            .WhereElementIsNotElementType()
            .Select(e => e.get_BoundingBox(sheet))
            .FirstOrDefault(bb => bb is not null);

        if (tbBox is not null)
        {
            double w = tbBox.Max.X - tbBox.Min.X;
            double h = tbBox.Max.Y - tbBox.Min.Y;

            // Leave generous margins for border (left/top/bottom) and typical right-side title strip.
            double leftMargin = Math.Max(25.0 * FeetPerMm, w * 0.04);
            double rightMargin = Math.Max(60.0 * FeetPerMm, w * 0.14);
            double topMargin = Math.Max(20.0 * FeetPerMm, h * 0.04);
            double bottomMargin = Math.Max(25.0 * FeetPerMm, h * 0.06);

            if (w > leftMargin + rightMargin + 0.2 && h > topMargin + bottomMargin + 0.2)
            {
                return new SheetLayoutPlanner.SheetArea(
                    tbBox.Min.X + leftMargin,
                    tbBox.Min.Y + bottomMargin,
                    tbBox.Max.X - rightMargin,
                    tbBox.Max.Y - topMargin);
            }
        }

        // Default A1-like usable area if no title block is placed.
        return new SheetLayoutPlanner.SheetArea(
            25.0 * FeetPerMm,
            25.0 * FeetPerMm,
            720.0 * FeetPerMm,
            560.0 * FeetPerMm);
    }

    private static string MakeUniqueSheetNumber(Document doc, string requested)
    {
        HashSet<string> existing = new FilteredElementCollector(doc)
            .OfClass(typeof(ViewSheet))
            .Cast<ViewSheet>()
            .Select(s => s.SheetNumber)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        string baseNum = string.IsNullOrWhiteSpace(requested) ? "S-01" : requested.Trim();
        if (!existing.Contains(baseNum))
        {
            return baseNum;
        }

        for (int i = 2; i < 1000; i++)
        {
            string candidate = $"{baseNum}-{i}";
            if (!existing.Contains(candidate))
            {
                return candidate;
            }
        }

        return $"{baseNum}-{Guid.NewGuid():N}"[..Math.Min(baseNum.Length + 5, 24)];
    }
}
