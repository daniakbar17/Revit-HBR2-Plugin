using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BoredpileRebarBuilder.BridgeTools.Models;
using BoredpileRebarBuilder.BridgeTools.Services;
using BoredpileRebarBuilder.BridgeTools.UI;

namespace BoredpileRebarBuilder.BridgeTools.Commands;

/// <summary>
/// Ribbon command: collects rebar from the chosen scope, builds a bar bending schedule (BBS)
/// from the user-tuned columns, optionally creates a native Revit rebar schedule and exports
/// the same table to Excel / CSV / printable HTML.
/// </summary>
[Transaction(TransactionMode.Manual)]
public sealed class RebarScheduleCommand : IExternalCommand
{
    private const string DialogTitle = "Rebar Schedule & Export";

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
                "Buka proyek Revit lalu jalankan Rebar Schedule dari tab Bridge Rebar.",
                TaskDialogIcon.TaskDialogIconInformation);
            return Result.Cancelled;
        }

        Document doc = uiDoc.Document;
        int selectionCount = uiDoc.Selection.GetElementIds().Count;

        RebarScheduleOptions options = RebarScheduleSettingsStore.Load();

        RebarScheduleDialog dialog = new(options, selectionCount);
        AttachToRevitWindow(dialog, commandData);

        if (dialog.ShowDialog() != true)
        {
            return Result.Cancelled;
        }

        RebarScheduleSettingsStore.Save(options);

        RebarScheduleResult result = new();

        List<RebarScheduleRow> rawRows =
            RebarScheduleExtractorService.ExtractRawRows(doc, uiDoc, options);

        // The options overload applies the user filter and sort rules, so the exported file,
        // the native Revit schedule and the summary totals always describe the same rows.
        List<RebarScheduleRow> rows = RebarScheduleCalculator.BuildRows(rawRows, options);

        result.RowCount = rows.Count;
        result.TotalBars = rows.Sum(row => row.Quantity);
        result.TotalLengthM = rows.Sum(row => row.TotalLengthM);
        result.TotalWeightKg = rows.Sum(row => row.TotalWeightKg);

        if (rows.Count == 0)
        {
            ShowMessage(
                "Tidak ada tulangan untuk dijadwalkan",
                "Tidak ada tulangan Structural Rebar yang terbaca pada cakupan yang dipilih. " +
                "Periksa cakupan tulangan, atau pilih elemen / view yang berisi pembesian lalu coba lagi.",
                TaskDialogIcon.TaskDialogIconWarning);
            return Result.Cancelled;
        }

        View? createdSchedule = null;

        if (options.CreateRevitSchedule)
        {
            using Transaction tx = new(doc, "Buat Rebar Schedule");
            tx.Start();

            createdSchedule = NativeRebarScheduleService.CreateNativeSchedule(doc, options, result);

            if (tx.Commit() != TransactionStatus.Committed)
            {
                ShowMessage(
                    "Transaksi dibatalkan",
                    "Revit membatalkan transaksi pembuatan Rebar Schedule sehingga tidak ada perubahan yang disimpan. " +
                    "Periksa pesan Revit lalu coba lagi.",
                    TaskDialogIcon.TaskDialogIconWarning);
                return Result.Failed;
            }
        }

        if (options.ExportFormat != ScheduleExportFormat.None)
        {
            result.ExportedFilePath = RebarScheduleExportService.Export(rows, options);
        }

        if (options.CreateRevitSchedule && options.OpenScheduleAfterCreate && createdSchedule is not null)
        {
            uiDoc.ActiveView = createdSchedule;
        }

        ShowSummary(result, options);
        return Result.Succeeded;
    }

    // ---------------------------------------------------------------- reporting

    private static void ShowSummary(RebarScheduleResult result, RebarScheduleOptions options)
    {
        StringBuilder sb = new();

        sb.AppendLine($"Total baris schedule: {result.RowCount.ToString("N0", CultureInfo.CurrentCulture)}");
        sb.AppendLine($"Total batang: {result.TotalBars.ToString("N0", CultureInfo.CurrentCulture)}");
        sb.AppendLine($"Total panjang: {result.TotalLengthM.ToString("N2", CultureInfo.CurrentCulture)} m");
        sb.AppendLine($"Total berat: {result.TotalWeightKg.ToString("N2", CultureInfo.CurrentCulture)} kg");

        var activeFilters = options.Filters;
        if (activeFilters is { Count: > 0 })
        {
            sb.AppendLine($"Filter aktif: {activeFilters.Count.ToString("N0", CultureInfo.CurrentCulture)}");
        }

        if (options.CreateRevitSchedule)
        {
            string scheduleName = string.IsNullOrWhiteSpace(result.CreatedScheduleName)
                ? options.ScheduleName
                : result.CreatedScheduleName;

            sb.AppendLine();
            sb.AppendLine($"Revit Schedule: {scheduleName}");
        }

        if (!string.IsNullOrWhiteSpace(result.ExportedFilePath))
        {
            sb.AppendLine();
            sb.AppendLine("File export:");
            sb.AppendLine($"    {result.ExportedFilePath}");
        }
        else if (options.ExportFormat != ScheduleExportFormat.None)
        {
            sb.AppendLine();
            sb.AppendLine("File export tidak tertulis. Periksa lokasi penyimpanan lalu coba lagi.");
        }

        AppendList(sb, "Catatan:", result.Notes);
        AppendList(sb, "Peringatan:", result.Warnings);

        TaskDialog dialog = new(DialogTitle)
        {
            MainIcon = result.Warnings.Count > 0
                ? TaskDialogIcon.TaskDialogIconWarning
                : TaskDialogIcon.TaskDialogIconInformation,
            MainInstruction = "Jadwal pembesian (BBS) berhasil dibuat.",
            MainContent = sb.ToString().TrimEnd(),
            CommonButtons = TaskDialogCommonButtons.Close
        };

        dialog.Show();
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
            sb.AppendLine($"    -  {item}");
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
            // A failed owner assignment must never block the schedule run.
        }
    }

    private static void ShowError(Exception ex)
    {
        TaskDialog dialog = new(DialogTitle)
        {
            MainIcon = TaskDialogIcon.TaskDialogIconError,
            MainInstruction = "Rebar Schedule gagal diselesaikan.",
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
