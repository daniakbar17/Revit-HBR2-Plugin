using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using Autodesk.Revit.UI;
using BoredpileRebarBuilder.BridgeTools.Models;
using BoredpileRebarBuilder.BridgeTools.Services;
using BoredpileRebarBuilder.BridgeTools.UI;

namespace BoredpileRebarBuilder.BridgeTools.Commands;

/// <summary>
/// Ribbon command: resolves the target concrete element (Bored Pile / Pile Cap / Kolom / Pierhead /
/// Pedestal LRB), paints smart defaults on <see cref="ViewGenerationOptions"/>, collects view
/// templates and title blocks, shows the options dialog, then generates the views and places them
/// on a new sheet.
/// </summary>
[Transaction(TransactionMode.Manual)]
public sealed class GenerateViewsCommand : IExternalCommand
{
    private const string DialogTitle = "Buat View Struktur Jembatan";

    private const string PickPrompt =
        "Pilih elemen struktur beton (Bored Pile / Pile Cap / Kolom / Pierhead / Pedestal LRB)";

    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        try
        {
            return ExecuteCore(commandData);
        }
        catch (Exception ex)
        {
            message = ex.Message;
            ShowError(ex);
            return Result.Failed;
        }
    }

    private static Result ExecuteCore(ExternalCommandData commandData)
    {
        UIDocument? uiDoc = commandData?.Application?.ActiveUIDocument;

        if (uiDoc?.Document is null)
        {
            ShowMessage(
                "Tidak ada dokumen aktif",
                "Buka proyek Revit lalu jalankan Buat View Struktur dari tab HBR 2 Rebar.",
                TaskDialogIcon.TaskDialogIconInformation);
            return Result.Cancelled;
        }

        Document doc = uiDoc.Document;

        Element? target = FindPreselectedTarget(uiDoc, doc);
        if (target is null)
        {
            Reference? picked;
            try
            {
                picked = uiDoc.Selection.PickObject(Autodesk.Revit.UI.Selection.ObjectType.Element, PickPrompt);
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                return Result.Cancelled;
            }

            if (picked is null)
            {
                return Result.Cancelled;
            }

            target = doc.GetElement(picked.ElementId);
            if (!IsPhysicalModelElement(target))
            {
                ShowMessage(
                    "Elemen tidak didukung",
                    "Elemen yang dipilih bukan elemen struktur beton. " +
                    "Pilih Bored Pile, Pile Cap, Kolom, Pierhead, atau Pedestal LRB " +
                    "(elemen model fisik, bukan view atau tulangan).",
                    TaskDialogIcon.TaskDialogIconWarning);
                return Result.Cancelled;
            }
        }

        ViewGenerationOptions options = new();
        string selectedElementSummary = ApplySmartDefaults(doc, target!, options);

        // StructureViewGeneratorService builds every Tampak and Potongan view with
        // ViewSection.CreateSection, so only section templates can be assigned to them.
        List<ComboItem> elevationTemplates = CollectViewTemplates(doc, ViewType.Section);
        List<ComboItem> sectionTemplates = CollectViewTemplates(doc, ViewType.Section);
        List<ComboItem> threeDTemplates = CollectThreeDTemplates(doc);
        List<ComboItem> titleBlocks = CollectTitleBlocks(doc, options);

        GenerateViewsDialog dialog = new(
            options,
            selectedElementSummary,
            elevationTemplates,
            sectionTemplates,
            threeDTemplates,
            titleBlocks);
        AttachToRevitWindow(dialog, commandData);

        if (dialog.ShowDialog() != true)
        {
            return Result.Cancelled;
        }

        ViewGenerationResult result = new();

        using Transaction tx = new(doc, "Buat View & Sheet Struktur");
        tx.Start();

        List<View> createdViews = new StructureViewGeneratorService().GenerateViews(doc, target!, options, result);
        ViewSheet? createdSheet = new SheetPlacementService().CreateSheetAndPlaceViews(doc, createdViews, options, result);

        if (tx.Commit() != TransactionStatus.Committed)
        {
            ShowMessage(
                "Transaksi dibatalkan",
                "Revit membatalkan transaksi pembuatan view sehingga tidak ada perubahan yang disimpan. " +
                "Periksa pesan Revit lalu coba lagi.",
                TaskDialogIcon.TaskDialogIconWarning);
            return Result.Failed;
        }

        if (options.ActivateSheetAfterCreate && createdSheet is not null)
        {
            uiDoc.ActiveView = createdSheet;
        }

        ShowSummary(result, options);
        return Result.Succeeded;
    }

    // ---------------------------------------------------------------- element resolution

    private static Element? FindPreselectedTarget(UIDocument uiDoc, Document doc)
    {
        foreach (ElementId id in uiDoc.Selection.GetElementIds())
        {
            Element? candidate = doc.GetElement(id);
            if (IsPhysicalModelElement(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static bool IsPhysicalModelElement(Element? element)
    {
        if (element is null
            || element is View
            || element is ElementType
            || element is Rebar
            || element is RebarInSystem
            || element is AreaReinforcement
            || element is PathReinforcement
            || element is RebarContainer)
        {
            return false;
        }

        // Only real modelled geometry is eligible; grids, levels, annotations and other
        // non-model categories must never be picked as a target element.
        return element.Category is { CategoryType: CategoryType.Model };
    }

    // ---------------------------------------------------------------- smart defaults

    /// <summary>
    /// Detects the structural preset from category / family / type / mark, then fills the
    /// naming and sheet defaults. Returns a short human-readable element summary.
    /// </summary>
    private static string ApplySmartDefaults(Document doc, Element element, ViewGenerationOptions options)
    {
        ElementType? elementType = doc.GetElement(element.GetTypeId()) as ElementType;
        string categoryName = element.Category?.Name ?? "(Tanpa Kategori)";

        string familyName = string.IsNullOrWhiteSpace(elementType?.FamilyName)
            ? categoryName
            : elementType!.FamilyName;

        string typeName = string.IsNullOrWhiteSpace(elementType?.Name)
            ? (string.IsNullOrWhiteSpace(element.Name) ? "(Tanpa Tipe)" : element.Name)
            : elementType!.Name;

        string mark = (element.get_Parameter(BuiltInParameter.ALL_MODEL_MARK)?.AsString() ?? string.Empty).Trim();
        string elementName = (element.Name ?? string.Empty).Trim();

        options.Preset = StructureViewPresetResolver.Resolve(categoryName, familyName, typeName, elementName, mark);

        StructureViewRecipe recipe = StructureViewRecipe.ForPreset(options.Preset);
        recipe.ApplyDefaults(options);

        // The element Mark wins over the recipe's default prefix; sheet naming follows the prefix.
        if (mark.Length > 0)
        {
            options.ViewPrefix = mark;
            options.SheetNumber = $"S-{options.ViewPrefix}";
            options.SheetName = recipe.BuildSheetName(options.ViewPrefix);
        }

        string markLabel = mark.Length > 0 ? mark : "-";
        return $"{familyName} : {typeName} (Mark: {markLabel})";
    }

    // ---------------------------------------------------------------- option collection

    /// <summary>
    /// View templates compatible with the requested view types, ordered by name. Callers must pass
    /// only the types produced by the generator: every Tampak (elevation) and Potongan (section)
    /// view is created with ViewSection.CreateSection, i.e. <see cref="ViewType.Section"/>.
    /// Assigning a template of another view type makes Revit throw an ArgumentException.
    /// </summary>
    private static List<ComboItem> CollectViewTemplates(Document doc, params ViewType[] allowedTypes)
    {
        List<ComboItem> items = [new ComboItem(-1L, "(Tanpa Template)")];

        if (allowedTypes is null || allowedTypes.Length == 0)
        {
            return items;
        }

        items.AddRange(new FilteredElementCollector(doc)
            .OfClass(typeof(View))
            .Cast<View>()
            .Where(v => v.IsTemplate && allowedTypes.Contains(v.ViewType))
            .OrderBy(v => v.Name, StringComparer.OrdinalIgnoreCase)
            .Select(v => new ComboItem(v.Id.Value, v.Name)));

        return items;
    }

    private static List<ComboItem> CollectThreeDTemplates(Document doc)
    {
        List<ComboItem> items = [new ComboItem(-1L, "(Tanpa Template)")];

        items.AddRange(new FilteredElementCollector(doc)
            .OfClass(typeof(View))
            .Cast<View>()
            .Where(v => v.IsTemplate && v.ViewType == ViewType.ThreeD)
            .OrderBy(v => v.Name, StringComparer.OrdinalIgnoreCase)
            .Select(v => new ComboItem(v.Id.Value, v.Name)));

        return items;
    }

    private static List<ComboItem> CollectTitleBlocks(Document doc, ViewGenerationOptions options)
    {
        List<ComboItem> items = new FilteredElementCollector(doc)
            .OfCategory(BuiltInCategory.OST_TitleBlocks)
            .WhereElementIsElementType()
            .OfClass(typeof(FamilySymbol))
            .Cast<FamilySymbol>()
            .Select(fs => new ComboItem(fs.Id.Value, $"{fs.FamilyName} : {fs.Name}"))
            .OrderBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (items.Count == 0)
        {
            items.Add(new ComboItem(-1L, "(Tanpa Title Block)"));
            return items;
        }

        if (options.TitleBlockTypeIdValue <= 0 && items[0].Value is long firstId)
        {
            options.TitleBlockTypeIdValue = firstId;
        }

        return items;
    }

    // ---------------------------------------------------------------- reporting

    private static void ShowSummary(ViewGenerationResult result, ViewGenerationOptions options)
    {
        string content = BuildSummaryContent(result, options);

        TaskDialog dialog = new(DialogTitle)
        {
            MainIcon = result.CreatedViews.Count > 0
                ? TaskDialogIcon.TaskDialogIconInformation
                : TaskDialogIcon.TaskDialogIconWarning,
            MainInstruction = result.CreatedViews.Count > 0
                ? "View dan sheet struktur berhasil dibuat."
                : "Tidak ada view baru yang dibuat.",
            MainContent = content,
            CommonButtons = TaskDialogCommonButtons.Close
        };

        dialog.Show();
    }

    private static string BuildSummaryContent(ViewGenerationResult result, ViewGenerationOptions options)
    {
        StringBuilder sb = new();

        if (result.CreatedViews.Count == 0)
        {
            sb.AppendLine("Tidak ada view yang dapat dibuat dari elemen ini. Periksa geometri elemen lalu coba lagi.");
        }
        else
        {
            sb.AppendLine($"View dibuat ({result.CreatedViews.Count}):");
            foreach (GeneratedViewInfo view in result.CreatedViews)
            {
                string elevation = view.ElevationMeters is double meters
                    ? $"  Â·  El. {meters.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture)} m"
                    : string.Empty;

                sb.AppendLine($"    â€¢  {view.Name}  ({view.Kind}){elevation}");
            }
        }

        if ((options.Preset is StructureViewPreset.BoredPile or StructureViewPreset.Kolom)
            && options.IncludeSpliceSections)
        {
            sb.AppendLine();
            sb.AppendLine(result.DetectedSpliceZoneCount > 0
                ? $"Zona sambungan besi terdeteksi: {result.DetectedSpliceZoneCount}"
                : "Zona sambungan besi tidak terdeteksi â€” dibuat potongan tipikal.");
        }

        if (result.CreatedSheetIdValue is not null)
        {
            sb.AppendLine();
            sb.AppendLine($"Sheet: {result.CreatedSheetNumber} â€” {result.CreatedSheetName}");
            sb.AppendLine($"Viewport ditempatkan: {result.PlacedViewportCount}");
        }
        else if (!options.CreateSheet)
        {
            sb.AppendLine();
            sb.AppendLine("Sheet tidak dibuat (opsi sheet dimatikan).");
        }

        if (options.IsolateTargetElement)
        {
            sb.AppendLine();
            sb.AppendLine("Isolasi elemen aktif (struktur lain disembunyikan).");
        }

        AppendList(sb, "Catatan:", result.Notes);
        AppendList(sb, "Peringatan:", result.Warnings);

        return sb.ToString().TrimEnd();
    }

    private static void AppendList(StringBuilder sb, string header, List<string> items)
    {
        if (items.Count == 0)
        {
            return;
        }

        sb.AppendLine();
        sb.AppendLine(header);
        foreach (string item in items)
        {
            sb.AppendLine($"    â€¢  {item}");
        }
    }

    // ---------------------------------------------------------------- UI helpers

    /// <summary>
    /// Owns the WPF dialog by the native Revit main window so it stays in front and
    /// is minimised together with Revit.
    /// </summary>
    private static void AttachToRevitWindow(Window window, ExternalCommandData? commandData)
    {
        IntPtr handle = commandData?.Application?.MainWindowHandle ?? IntPtr.Zero;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        try
        {
            new WindowInteropHelper(window) { Owner = handle };
        }
        catch (Exception)
        {
            // A failed owner assignment must never block view generation.
        }
    }

    private static void ShowError(Exception ex)
    {
        TaskDialog dialog = new(DialogTitle)
        {
            MainIcon = TaskDialogIcon.TaskDialogIconError,
            MainInstruction = "Buat View Struktur gagal diselesaikan.",
            MainContent = ex.Message,
            ExpandedContent = ex.ToString(),
            CommonButtons = TaskDialogCommonButtons.Close
        };

        dialog.Show();
    }

    private static void ShowMessage(string instruction, string content, TaskDialogIcon icon)
    {
        TaskDialog dialog = new(DialogTitle)
        {
            MainIcon = icon,
            MainInstruction = instruction,
            MainContent = content,
            CommonButtons = TaskDialogCommonButtons.Close
        };

        dialog.Show();
    }
}
