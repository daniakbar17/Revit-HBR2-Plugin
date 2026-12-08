using System.Text;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using BoredpileRebarBuilder.Models;
using BoredpileRebarBuilder.Pilecap.Models;
using BoredpileRebarBuilder.Pilecap.Revit;
using BoredpileRebarBuilder.Pilecap.Services;
using BoredpileRebarBuilder.Pilecap.UI;
using BoredpileRebarBuilder.Revit;

namespace BoredpileRebarBuilder.Pilecap.Commands;

/// <summary>
/// External command that launches the Pilecap Rebar Builder workflow on selected structural foundations.
/// </summary>
[Transaction(TransactionMode.Manual)]
public sealed class BuildPilecapRebarCommand : IExternalCommand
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

        List<Element> selectedElements = GetPreselectedFoundations(doc, uidoc);
        if (selectedElements.Count == 0)
        {
            try
            {
                IList<Reference> refs = uidoc.Selection.PickObjects(
                    ObjectType.Element,
                    new PilecapSelectionFilter(),
                    "Pilih satu atau lebih Pilecap...");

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

        var pilecaps = new List<PilecapGeometryInfo>();
        foreach (Element el in selectedElements)
        {
            PilecapGeometryInfo? info = PilecapGeometryExtractor.Extract(doc, el);
            if (info is not null)
                pilecaps.Add(info);
        }

        if (pilecaps.Count == 0)
        {
            TaskDialog.Show("Pilecap Rebar Builder", "Tidak ada elemen Pilecap (Structural Foundations) yang valid.");
            return Result.Cancelled;
        }

        var cache = new RebarLookupCache(doc);
        DocumentRebarCatalog catalog = cache.ToCatalog();
        PilecapRebarConfig initialConfig = LoadDefaultConfig();

        var win = new PilecapBuilderWindow(pilecaps, catalog, initialConfig);
        _ = new WindowInteropHelper(win)
        {
            Owner = commandData.Application.MainWindowHandle
        };

        if (win.ShowDialog() != true)
            return Result.Cancelled;

        var engine = new PilecapRebarCreatorEngine();
        List<PilecapBuildReport> reports = engine.BuildForPilecaps(doc, pilecaps, win.ResultConfig);

        ShowBuildSummary(reports);
        return Result.Succeeded;
    }

    private static List<Element> GetPreselectedFoundations(Document doc, UIDocument uidoc)
    {
        var result = new List<Element>();
        foreach (ElementId id in uidoc.Selection.GetElementIds())
        {
            Element? el = doc.GetElement(id);
            if (el?.Category?.BuiltInCategory == BuiltInCategory.OST_StructuralFoundation)
            {
                result.Add(el);
            }
        }
        return result;
    }

    private static PilecapRebarConfig LoadDefaultConfig()
    {
        PilecapRebarConfig fallback = PilecapRebarConfig.CreateHbr2P147SDefault();
        try
        {
            var presetService = new PilecapPresetService();
            presetService.EnsureDefaultPreset();
            return presetService.LoadPreset(fallback.PresetName) ?? fallback;
        }
        catch
        {
            return fallback;
        }
    }

    private static void ShowBuildSummary(IReadOnlyList<PilecapBuildReport> reports)
    {
        int okCount = reports.Count(r => r.Success);
        int failCount = reports.Count - okCount;

        var sb = new StringBuilder();
        sb.AppendLine($"Selesai memproses {reports.Count} pilecap ({okCount} berhasil, {failCount} gagal).");
        sb.AppendLine();

        foreach (PilecapBuildReport r in reports)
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

        var td = new TaskDialog("Pilecap Rebar Builder — Ringkasan")
        {
            MainInstruction = failCount == 0
                ? $"Berhasil membuat tulangan untuk {okCount} Pilecap."
                : $"Selesai dengan {failCount} error dari {reports.Count} Pilecap.",
            MainContent = sb.ToString()
        };
        td.Show();
    }

    private sealed class PilecapSelectionFilter : ISelectionFilter
    {
        public bool AllowElement(Element elem) =>
            elem?.Category?.BuiltInCategory == BuiltInCategory.OST_StructuralFoundation;

        public bool AllowReference(Reference reference, XYZ position) => false;
    }
}
