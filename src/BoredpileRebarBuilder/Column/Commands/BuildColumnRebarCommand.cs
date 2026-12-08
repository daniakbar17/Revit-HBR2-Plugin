using System.Text;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using BoredpileRebarBuilder.Column.Models;
using BoredpileRebarBuilder.Column.Revit;
using BoredpileRebarBuilder.Column.Services;
using BoredpileRebarBuilder.Column.UI;
using BoredpileRebarBuilder.Models;
using BoredpileRebarBuilder.Revit;

namespace BoredpileRebarBuilder.Column.Commands;

/// <summary>
/// External command that launches the Column Rebar Builder workflow on selected structural columns or piers.
/// </summary>
[Transaction(TransactionMode.Manual)]
public sealed class BuildColumnRebarCommand : IExternalCommand
{
    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        UIDocument uidoc = commandData.Application.ActiveUIDocument;
        if (uidoc is null)
        {
            message = "Tidak ada dokumen Revit yang aktif.";
            return Result.Failed;
        }

        Document doc = uidoc.Document;

        List<Element> selectedElements = GetPreselectedColumns(doc, uidoc);
        if (selectedElements.Count == 0)
        {
            try
            {
                IList<Reference> refs = uidoc.Selection.PickObjects(
                    ObjectType.Element,
                    new ColumnSelectionFilter(),
                    "Pilih satu atau lebih Kolom / Pier...");

                foreach (Reference r in refs)
                {
                    Element? el = doc.GetElement(r);
                    if (el is not null)
                        selectedElements.Add(el);
                }
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                return Result.Cancelled;
            }
        }

        var columns = new List<ColumnGeometryInfo>();
        foreach (Element el in selectedElements)
        {
            ColumnGeometryInfo? info = ColumnGeometryExtractor.Extract(doc, el);
            if (info is not null)
                columns.Add(info);
        }

        if (columns.Count == 0)
        {
            TaskDialog.Show("Column Rebar Builder", "Tidak ada elemen Kolom / Pier (Structural Columns atau Structural Foundations) yang valid.");
            return Result.Cancelled;
        }

        var cache = new RebarLookupCache(doc);
        DocumentRebarCatalog catalog = cache.ToCatalog();
        ColumnRebarConfig initialConfig = LoadDefaultConfig();

        var win = new ColumnBuilderWindow(columns, catalog, initialConfig);
        _ = new WindowInteropHelper(win)
        {
            Owner = commandData.Application.MainWindowHandle
        };

        if (win.ShowDialog() != true)
            return Result.Cancelled;

        var engine = new ColumnRebarCreatorEngine();
        List<ColumnBuildReport> reports = engine.BuildForColumns(doc, columns, win.ResultConfig);

        ShowBuildSummary(reports);
        return Result.Succeeded;
    }

    private static List<Element> GetPreselectedColumns(Document doc, UIDocument uidoc)
    {
        var result = new List<Element>();
        foreach (ElementId id in uidoc.Selection.GetElementIds())
        {
            Element? el = doc.GetElement(id);
            BuiltInCategory? bic = el?.Category?.BuiltInCategory;
            if (bic == BuiltInCategory.OST_StructuralColumns ||
                bic == BuiltInCategory.OST_StructuralFoundation)
            {
                result.Add(el!);
            }
        }
        return result;
    }

    private static ColumnRebarConfig LoadDefaultConfig()
    {
        ColumnRebarConfig fallback = ColumnRebarConfig.CreateHbr2P147SDefault();
        try
        {
            var presetService = new ColumnPresetService();
            presetService.EnsureDefaultPreset();
            return presetService.LoadPreset(fallback.PresetName) ?? fallback;
        }
        catch
        {
            return fallback;
        }
    }

    private static void ShowBuildSummary(IReadOnlyList<ColumnBuildReport> reports)
    {
        int okCount = reports.Count(r => r.Success);
        int failCount = reports.Count - okCount;

        var sb = new StringBuilder();
        sb.AppendLine($"Selesai memproses {reports.Count} kolom/pier ({okCount} berhasil, {failCount} gagal).");
        sb.AppendLine();

        foreach (ColumnBuildReport r in reports)
        {
            if (r.Success)
            {
                sb.AppendLine($"• {r.HostName} (ID {r.HostId}): {r.CreatedSets}/{r.ExpectedSets} set, {r.TotalBars}/{r.ExpectedBars} batang");

                if (r.DeletedOldSets > 0)
                    sb.AppendLine($"  Dihapus lama: {r.DeletedOldSets} set");

                if (r.CreatedByType.Count > 0)
                {
                    string breakdown = string.Join(", ",
                        r.CreatedByType.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                            .Select(kv => $"{kv.Key}:{kv.Value}"));
                    sb.AppendLine($"  Rincian: {breakdown}");
                }
            }
            else
            {
                sb.AppendLine($"• {r.HostName} (ID {r.HostId}): GAGAL — {r.ErrorMessage}");
            }

            foreach (string w in r.Warnings)
            {
                sb.AppendLine($"  [Peringatan] {w}");
            }
        }

        var td = new TaskDialog("Column Rebar Builder — Ringkasan")
        {
            MainInstruction = failCount == 0
                ? $"Berhasil membuat tulangan untuk {okCount} Kolom / Pier."
                : $"Selesai dengan {failCount} error dari {reports.Count} Kolom / Pier.",
            MainContent = sb.ToString()
        };
        td.Show();
    }

    private sealed class ColumnSelectionFilter : ISelectionFilter
    {
        public bool AllowElement(Element elem)
        {
            BuiltInCategory? bic = elem?.Category?.BuiltInCategory;
            return bic == BuiltInCategory.OST_StructuralColumns ||
                   bic == BuiltInCategory.OST_StructuralFoundation;
        }

        public bool AllowReference(Reference reference, XYZ position) => false;
    }
}
