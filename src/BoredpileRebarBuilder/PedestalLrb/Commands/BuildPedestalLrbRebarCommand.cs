using System.Text;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using BoredpileRebarBuilder.PedestalLrb.Models;
using BoredpileRebarBuilder.PedestalLrb.Revit;
using BoredpileRebarBuilder.PedestalLrb.Services;
using BoredpileRebarBuilder.PedestalLrb.UI;

namespace BoredpileRebarBuilder.PedestalLrb.Commands;

/// <summary>
/// External command that launches the Pedestal LRB Rebar Builder workflow.
/// </summary>
[Transaction(TransactionMode.Manual)]
public sealed class BuildPedestalLrbRebarCommand : IExternalCommand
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

        List<Element> selectedElements = GetPreselectedPedestals(doc, uidoc);
        if (selectedElements.Count == 0)
        {
            try
            {
                IList<Reference> refs = uidoc.Selection.PickObjects(
                    ObjectType.Element,
                    new PedestalLrbSelectionFilter(),
                    "Pilih satu atau lebih Pedestal LRB (Structural Foundation / Generic Model)...");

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

        var selectedGeoms = new List<PedestalLrbGeometryInfo>();
        foreach (Element el in selectedElements)
        {
            PedestalLrbGeometryInfo? geom = PedestalLrbGeometryExtractor.Extract(doc, el);
            if (geom is not null)
                selectedGeoms.Add(geom);
        }

        if (selectedGeoms.Count == 0)
        {
            TaskDialog.Show("Pedestal LRB Rebar Builder", "Tidak ada elemen Pedestal LRB yang valid untuk diekstrak.");
            return Result.Cancelled;
        }

        PedestalLrbRebarConfig initialConfig = LoadDefaultConfig();

        var win = new PedestalLrbBuilderWindow(selectedGeoms, initialConfig);
        _ = new WindowInteropHelper(win)
        {
            Owner = commandData.Application.MainWindowHandle
        };

        if (win.ShowDialog() != true)
            return Result.Cancelled;

        var engine = new PedestalLrbRebarCreatorEngine();
        List<PedestalLrbBuildReport> reports = engine.BuildForPedestals(doc, selectedGeoms, win.ResultConfig);

        ShowBuildSummary(reports);
        return reports.Any(r => r.Success) ? Result.Succeeded : Result.Failed;
    }

    private static List<Element> GetPreselectedPedestals(Document doc, UIDocument uidoc)
    {
        var result = new List<Element>();
        foreach (ElementId id in uidoc.Selection.GetElementIds())
        {
            Element? el = doc.GetElement(id);
            if (PedestalLrbGeometryExtractor.IsSupportedHost(el))
                result.Add(el!);
        }
        return result;
    }

    private static PedestalLrbRebarConfig LoadDefaultConfig()
    {
        try
        {
            var svc = new PedestalLrbPresetService();
            svc.EnsureDefaultPreset();
            return svc.LoadPreset("HBR2-PedestalLRB-P147S");
        }
        catch
        {
            return PedestalLrbRebarConfig.CreateHbr2P147SDefault();
        }
    }

    private static void ShowBuildSummary(IReadOnlyList<PedestalLrbBuildReport> reports)
    {
        int okCount = reports.Count(r => r.Success);
        int failCount = reports.Count - okCount;
        int totalSets = reports.Where(r => r.Success).Sum(r => r.CreatedSets);
        int totalBars = reports.Where(r => r.Success).Sum(r => r.TotalBars);

        var sb = new StringBuilder();
        sb.AppendLine($"Pedestal berhasil: {okCount}/{reports.Count} (gagal: {failCount})");
        sb.AppendLine($"Total Rebar Set dibuat: {totalSets} | Total Batang: {totalBars}");
        sb.AppendLine();

        foreach (PedestalLrbBuildReport r in reports.Take(10))
        {
            if (r.Success)
            {
                string breakdown = string.Join(", ", r.CreatedByType.Select(kv => $"{kv.Key}={kv.Value}"));
                sb.AppendLine($"[OK] {r.HostName} (ID {r.HostId}): {r.CreatedSets} set / {r.TotalBars} btg [{breakdown}] (hapus lama: {r.DeletedOldSets})");
            }
            else
            {
                sb.AppendLine($"[GAGAL] {r.HostName} (ID {r.HostId}): {r.ErrorMessage}");
            }
        }

        if (reports.Count > 10)
            sb.AppendLine($"... dan {reports.Count - 10} pedestal lainnya.");

        TaskDialog.Show("Pedestal LRB Rebar Builder — Ringkasan", sb.ToString());
    }

    private sealed class PedestalLrbSelectionFilter : ISelectionFilter
    {
        public bool AllowElement(Element elem) => PedestalLrbGeometryExtractor.IsSupportedHost(elem);
        public bool AllowReference(Reference reference, XYZ position) => false;
    }
}
