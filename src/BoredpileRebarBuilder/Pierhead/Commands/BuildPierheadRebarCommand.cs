using System.Text;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using BoredpileRebarBuilder.Pierhead.Core;
using BoredpileRebarBuilder.Pierhead.Models;
using BoredpileRebarBuilder.Pierhead.Revit;
using BoredpileRebarBuilder.Pierhead.Services;
using BoredpileRebarBuilder.Pierhead.UI;

namespace BoredpileRebarBuilder.Pierhead.Commands;

/// <summary>
/// External command that launches the Pierhead Rebar Builder workflow (interactive single/multi-selection or 400-pier Batch CSV).
/// </summary>
[Transaction(TransactionMode.Manual)]
public sealed class BuildPierheadRebarCommand : IExternalCommand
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

        List<Element> selectedElements = GetPreselectedPierheads(doc, uidoc);
        if (selectedElements.Count == 0)
        {
            try
            {
                IList<Reference> refs = uidoc.Selection.PickObjects(
                    ObjectType.Element,
                    new PierheadSelectionFilter(),
                    "Pilih satu atau lebih Pierhead (GenericModel / StructuralFraming / Foundation / Column)...");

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

        var selectedPairs = new List<(Element Host, PierheadGeometryInfo Geom)>();
        foreach (Element el in selectedElements)
        {
            PierheadGeometryInfo? geom = PierheadGeometryExtractor.Extract(doc, el);
            if (geom is not null)
                selectedPairs.Add((el, geom));
        }

        if (selectedPairs.Count == 0)
        {
            TaskDialog.Show("Pierhead Rebar Builder", "Tidak ada elemen Pierhead yang valid untuk diekstrak.");
            return Result.Cancelled;
        }

        PierheadRebarConfig initialConfig = LoadDefaultConfig();
        List<PierheadGeometryInfo> selectedGeoms = selectedPairs.Select(p => p.Geom).ToList();

        var win = new PierheadBuilderWindow(selectedGeoms, initialConfig);
        _ = new WindowInteropHelper(win)
        {
            Owner = commandData.Application.MainWindowHandle
        };

        if (win.ShowDialog() != true)
            return Result.Cancelled;

        var engine = new PierheadRebarCreatorEngine();
        PierheadBuildReport report;

        if (win.RunBatchCsvRequested && !string.IsNullOrWhiteSpace(win.BatchCsvPath))
        {
            report = RunBatchCsv(doc, engine, win.BatchCsvPath, win.ResultConfig);
        }
        else
        {
            var items = new List<(Element, PierheadGeometryInfo, PierheadRebarConfig, PierheadPlan)>(selectedPairs.Count);
            foreach (var (host, geom) in selectedPairs)
            {
                PierheadPlan plan = PierheadLayoutCalculator.Calculate(geom, win.ResultConfig);
                items.Add((host, geom, win.ResultConfig, plan));
            }

            report = engine.BuildBatch(doc, items);
        }

        ShowBuildSummary(report);
        return report.Success ? Result.Succeeded : Result.Failed;
    }

    private static PierheadBuildReport RunBatchCsv(
        Document doc,
        PierheadRebarCreatorEngine engine,
        string csvPath,
        PierheadRebarConfig fallbackConfig)
    {
        List<PierheadBatchEntry> entries = PierheadPresetService.LoadBatchCsv(csvPath);
        if (entries.Count == 0)
        {
            return new PierheadBuildReport
            {
                Success = false,
                ErrorMessage = $"File Batch CSV '{csvPath}' tidak berisi entri pierhead."
            };
        }

        List<Element> allCandidates = CollectAllPierheadCandidates(doc);
        var byId = new Dictionary<long, Element>();
        var byName = new Dictionary<string, Element>(StringComparer.OrdinalIgnoreCase);

        foreach (Element el in allCandidates)
        {
            byId[el.Id.Value] = el;

            string? mark = el.get_Parameter(BuiltInParameter.ALL_MODEL_MARK)?.AsString()?.Trim();
            if (!string.IsNullOrWhiteSpace(mark))
                byName.TryAdd(mark, el);

            if (!string.IsNullOrWhiteSpace(el.Name))
                byName.TryAdd(el.Name.Trim(), el);
        }

        var presetService = new PierheadPresetService();
        var presetCache = new Dictionary<string, PierheadRebarConfig>(StringComparer.OrdinalIgnoreCase);
        var batchItems = new List<(Element, PierheadGeometryInfo, PierheadRebarConfig, PierheadPlan)>();
        var unmatched = new List<string>();

        foreach (PierheadBatchEntry entry in entries)
        {
            Element? host = null;
            if (entry.HostElementId.HasValue)
                byId.TryGetValue(entry.HostElementId.Value, out host);

            if (host is null && !string.IsNullOrWhiteSpace(entry.PierName))
                byName.TryGetValue(entry.PierName.Trim(), out host);

            if (host is null)
            {
                unmatched.Add($"{entry.PierName} (ID: {entry.HostElementId?.ToString() ?? "-"})");
                continue;
            }

            PierheadGeometryInfo? geom = PierheadGeometryExtractor.Extract(doc, host);
            if (geom is null)
            {
                unmatched.Add($"{entry.PierName} (gagal ekstrak geometri)");
                continue;
            }

            if (!string.IsNullOrWhiteSpace(entry.PierName))
                geom.PierTag = entry.PierName.Trim();

            if (!presetCache.TryGetValue(entry.PresetName, out PierheadRebarConfig? cfg))
            {
                try
                {
                    cfg = presetService.LoadPreset(entry.PresetName);
                }
                catch
                {
                    cfg = fallbackConfig;
                }
                presetCache[entry.PresetName] = cfg;
            }

            PierheadPlan plan = PierheadLayoutCalculator.Calculate(geom, cfg);
            batchItems.Add((host, geom, cfg, plan));
        }

        PierheadBuildReport report = engine.BuildBatch(doc, batchItems);
        if (unmatched.Count > 0)
        {
            report.Warnings.Add($"{unmatched.Count} entri CSV tidak ditemukan/valid: {string.Join(", ", unmatched.Take(10))}");
        }
        return report;
    }

    private static List<Element> GetPreselectedPierheads(Document doc, UIDocument uidoc)
    {
        var result = new List<Element>();
        foreach (ElementId id in uidoc.Selection.GetElementIds())
        {
            Element? el = doc.GetElement(id);
            if (PierheadGeometryExtractor.IsSupportedHost(el))
                result.Add(el!);
        }
        return result;
    }

    private static List<Element> CollectAllPierheadCandidates(Document doc)
    {
        var filter = new ElementMulticategoryFilter(new[]
        {
            BuiltInCategory.OST_GenericModel,
            BuiltInCategory.OST_StructuralFraming,
            BuiltInCategory.OST_StructuralFoundation,
            BuiltInCategory.OST_StructuralColumns
        });

        return new FilteredElementCollector(doc)
            .WherePasses(filter)
            .WhereElementIsNotElementType()
            .ToList();
    }

    private static PierheadRebarConfig LoadDefaultConfig()
    {
        PierheadRebarConfig fallback = PierheadRebarConfig.CreateHbr2P147SDefault();
        try
        {
            var presetService = new PierheadPresetService();
            presetService.EnsureDefaultPreset();
            return presetService.LoadPreset(fallback.PresetName);
        }
        catch
        {
            return fallback;
        }
    }

    private static void ShowBuildSummary(PierheadBuildReport report)
    {
        var sb = new StringBuilder();
        sb.AppendLine(report.FormatSummary());

        if (report.PierResults.Count <= 15)
        {
            foreach (PierheadPierResult pr in report.PierResults)
            {
                string status = pr.Success
                    ? $"{pr.CreatedSets} set ({pr.VaryingSets} varying), {pr.CreatedBars} bar, {pr.EstimatedTotalKg:F1} kg, min cover {pr.MinCoverMm:F1} mm"
                    : $"GAGAL — {pr.ErrorMessage}";
                sb.AppendLine($"• {pr.PierTag} (ID {pr.HostId}): {status}");
            }
        }

        int okCount = report.PierResults.Count(r => r.Success);
        int failCount = report.PierResults.Count - okCount;

        var td = new TaskDialog("Pierhead Rebar Builder — Ringkasan")
        {
            MainInstruction = failCount == 0
                ? $"Berhasil membuat tulangan untuk {okCount} Pierhead ({report.CreatedBars} batang, {report.EstimatedTotalKg:F1} kg)."
                : $"Selesai dengan {failCount} error dari {report.PierResults.Count} Pierhead.",
            MainContent = sb.ToString()
        };
        td.Show();
    }

    private sealed class PierheadSelectionFilter : ISelectionFilter
    {
        public bool AllowElement(Element elem) => PierheadGeometryExtractor.IsSupportedHost(elem);

        public bool AllowReference(Reference reference, XYZ position) => false;
    }
}
