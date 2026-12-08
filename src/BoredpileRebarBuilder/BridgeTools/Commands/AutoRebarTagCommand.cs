#pragma warning disable CS0618 // IExternalCommand.Execute still uses ElementSet in the Revit API.

using System.Windows;
using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BoredpileRebarBuilder.BridgeTools.Geometry;
using BoredpileRebarBuilder.BridgeTools.Models;
using BoredpileRebarBuilder.BridgeTools.Services;
using BoredpileRebarBuilder.BridgeTools.UI;

namespace BoredpileRebarBuilder.BridgeTools.Commands;

/// <summary>
/// Ribbon command: validates the active view, collects available tag / MRA types,
/// shows the options dialog and hands the work to the orchestrator.
/// </summary>
[Transaction(TransactionMode.Manual)]
public sealed class AutoRebarTagCommand : IExternalCommand
{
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
                "Buka proyek Revit lalu aktifkan view denah, potongan, atau elevasi sebelum menjalankan Auto Tag Tulangan.",
                TaskDialogIcon.TaskDialogIconInformation);
            return Result.Cancelled;
        }

        Document doc = uiDoc.Document;
        View view = uiDoc.ActiveView;

        if (!ViewPlaneProjection.IsViewSupported(view))
        {
            ShowUnsupportedView(view);
            return Result.Cancelled;
        }

        List<RebarTagTypeChoice> tagTypes = CollectRebarTagTypes(doc);
        List<MraTypeChoice> mraTypes = CollectMraTypes(doc);

        TaggingOptions options = SettingsStore.Load() ?? new TaggingOptions();
        int selectionCount = uiDoc.Selection.GetElementIds().Count;

        AutoTagDialog dialog = new(options, tagTypes, mraTypes, selectionCount);
        AttachToRevitWindow(dialog, commandData);

        if (dialog.ShowDialog() != true)
        {
            return Result.Cancelled;
        }

        SettingsStore.Save(options);

        TaggingResult result = new AutoTagOrchestrator().Execute(doc, uiDoc, view, options);

        SummaryDialog summary = new(result);
        AttachToRevitWindow(summary, commandData);
        summary.ShowDialog();

        return Result.Succeeded;
    }

    private static List<RebarTagTypeChoice> CollectRebarTagTypes(Document doc)
    {
        return new FilteredElementCollector(doc)
            .OfCategory(BuiltInCategory.OST_RebarTags)
            .WhereElementIsElementType()
            .OfClass(typeof(FamilySymbol))
            .Cast<FamilySymbol>()
            .Select(symbol => new RebarTagTypeChoice(
                symbol.Id.Value,
                $"{symbol.FamilyName} : {symbol.Name}"))
            .OrderBy(choice => choice.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static List<MraTypeChoice> CollectMraTypes(Document doc)
    {
        return new FilteredElementCollector(doc)
            .OfClass(typeof(MultiReferenceAnnotationType))
            .Cast<MultiReferenceAnnotationType>()
            .Select(type => new MraTypeChoice(
                type.Id.Value,
                string.IsNullOrWhiteSpace(type.Name) ? type.Id.ToString() : type.Name))
            .OrderBy(choice => choice.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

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
            // A failed owner assignment must never block tagging.
        }
    }

    private static void ShowUnsupportedView(View? view)
    {
        string intro;
        if (view is null)
        {
            intro = "Tidak ada view yang aktif.";
        }
        else if (view.IsTemplate)
        {
            intro = $"'{view.Name}' adalah view template. View template tidak dapat memuat anotasi.";
        }
        else
        {
            intro = $"'{view.Name}' adalah view {view.ViewType}, yang tidak dapat memuat anotasi tulangan.";
        }

        ShowMessage(
            "View ini tidak didukung",
            intro + "\n\n" +
            "Auto Tag Tulangan bekerja pada view 2D yang dapat memuat tag tulangan dan " +
            "Multi-Rebar Annotation:\n" +
            "    •  Floor Plan / Structural Plan\n" +
            "    •  Ceiling Plan\n" +
            "    •  Section\n" +
            "    •  Elevation\n" +
            "    •  Detail / Callout\n\n" +
            "Buka salah satu view tersebut lalu jalankan kembali perintah ini.",
            TaskDialogIcon.TaskDialogIconWarning);
    }

    private static void ShowError(Exception ex)
    {
        TaskDialog dialog = new("Auto Tag Tulangan Jembatan")
        {
            MainIcon = TaskDialogIcon.TaskDialogIconError,
            MainInstruction = "Auto Tag Tulangan gagal diselesaikan.",
            MainContent = ex.Message,
            ExpandedContent = ex.ToString(),
            CommonButtons = TaskDialogCommonButtons.Close
        };

        dialog.Show();
    }

    private static void ShowMessage(string instruction, string content, TaskDialogIcon icon)
    {
        TaskDialog dialog = new("Auto Tag Tulangan Jembatan")
        {
            MainIcon = icon,
            MainInstruction = instruction,
            MainContent = content,
            CommonButtons = TaskDialogCommonButtons.Close
        };

        dialog.Show();
    }
}
