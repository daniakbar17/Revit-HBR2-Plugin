using System.Text;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using BoredpileRebarBuilder.Models;
using BoredpileRebarBuilder.Revit;
using BoredpileRebarBuilder.Services;
using BoredpileRebarBuilder.UI;

namespace BoredpileRebarBuilder.Commands;

/// <summary>
/// External command that launches the Boredpile Rebar Builder workflow on selected structural foundations.
/// </summary>
[Transaction(TransactionMode.Manual)]
public sealed class BuildBoredpileRebarCommand : IExternalCommand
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
                    new BoredpileSelectionFilter(),
                    "Pilih satu atau lebih Boredpile...");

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

        var piles = new List<PileGeometryInfo>();
        foreach (Element el in selectedElements)
        {
            PileGeometryInfo? info = PileGeometryExtractor.Extract(doc, el);
            if (info is not null)
                piles.Add(info);
        }

        if (piles.Count == 0)
        {
            TaskDialog.Show("Boredpile Rebar Builder", "Tidak ada elemen Boredpile (Structural Foundations) yang valid.");
            return Result.Cancelled;
        }

        var cache = new RebarLookupCache(doc);
        DocumentRebarCatalog catalog = cache.ToCatalog();
        RebarConfig initialConfig = LoadDefaultConfig();

        var win = new BuilderWindow(piles, catalog, initialConfig);
        _ = new WindowInteropHelper(win)
        {
            Owner = commandData.Application.MainWindowHandle
        };

        if (win.ShowDialog() != true)
            return Result.Cancelled;

        var engine = new RebarCreatorEngine();
        List<BuildReport> reports = engine.BuildForPiles(doc, piles, win.ResultConfig);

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

    private static RebarConfig LoadDefaultConfig()
    {
        RebarConfig fallback = RebarConfig.CreateHbr2Dia1800Default();
        try
        {
            var presetService = new PresetService();
            presetService.EnsureDefaultPreset();
            return presetService.LoadPreset(fallback.PresetName) ?? fallback;
        }
        catch
        {
            return fallback;
        }
    }

    private static void ShowBuildSummary(IReadOnlyList<BuildReport> reports)
    {
        int okCount = reports.Count(r => r.Success);
        int failCount = reports.Count - okCount;

        var sb = new StringBuilder();
        sb.AppendLine($"Selesai memproses {reports.Count} pile ({okCount} berhasil, {failCount} gagal).");
        sb.AppendLine();

        foreach (BuildReport r in reports)
        {
            if (r.Success)
            {
                sb.AppendLine($"• {r.HostName} (ID {r.HostId}): {r.CreatedSets} set, {r.TotalBars} batang, " +
                              $"err center spiral max = {r.MaxSpiralCenterErrorXY_mm:F2} mm");

                if (r.DeletedOldSets > 0)
                    sb.AppendLine($"  Dihapus lama: {r.DeletedOldSets} set");

                if (r.CreatedByType.Count > 0)
                {
                    string breakdown = string.Join(", ",
                        r.CreatedByType.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                            .Select(kv => $"{kv.Key}:{kv.Value}"));
                    sb.AppendLine($"  Rincian: {breakdown}");
                }

                if (r.MaxDowelToMainDist_mm > 0)
                {
                    sb.AppendLine($"  Jarak B5 ke tulangan utama: {r.MinDowelToMainDist_mm:F1}–{r.MaxDowelToMainDist_mm:F1} mm");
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

        var td = new TaskDialog("Boredpile Rebar Builder — Ringkasan")
        {
            MainInstruction = failCount == 0
                ? $"Berhasil membuat tulangan untuk {okCount} Boredpile."
                : $"Selesai dengan {failCount} error dari {reports.Count} Boredpile.",
            MainContent = sb.ToString()
        };
        td.Show();
    }

    private sealed class BoredpileSelectionFilter : ISelectionFilter
    {
        public bool AllowElement(Element elem) =>
            elem?.Category?.BuiltInCategory == BuiltInCategory.OST_StructuralFoundation;

        public bool AllowReference(Reference reference, XYZ position) => false;
    }
}
