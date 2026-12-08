using System.IO;
using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;

namespace BoredpileRebarBuilder.Revit;

public sealed class RebarTransferReport
{
    public int TransferredBarTypes { get; set; }
    public int TransferredShapes { get; set; }
    public int TransferredHookTypes { get; set; }
    public List<string> TransferredNames { get; } = new();
    public List<string> Warnings { get; } = new();

    public bool AnyTransferred =>
        TransferredBarTypes + TransferredShapes + TransferredHookTypes > 0;
}

/// <summary>
/// Automatically transfers missing RebarBarType, RebarShape, and RebarHookType elements
/// from a reference HBR2 .rvt template into the active Revit document.
/// </summary>
public static class RebarStandardTransferService
{
    public const string DefaultTemplateRvtPath =
        @"D:\HARBOUR ROAD 2\DATA BIM\LOD 350\Tulangan Selatan\Struktur Dimensi P147.S Tulangan TPLT 2.rvt";

    public static void EnsureRequiredStandards(
        Document targetDoc,
        RebarLookupCache cache,
        IEnumerable<string?> requiredBarTypes,
        IEnumerable<string?> requiredShapes,
        IEnumerable<string?> requiredHookTypes,
        bool autoTransferEnabled,
        string? templateRvtPath,
        out RebarTransferReport report)
    {
        ArgumentNullException.ThrowIfNull(targetDoc);
        ArgumentNullException.ThrowIfNull(cache);

        report = new RebarTransferReport();
        if (!autoTransferEnabled)
            return;

        List<string> missingBarTypes = requiredBarTypes
            .Where(n => !string.IsNullOrWhiteSpace(n) && !cache.TryGetBarType(n!, out _))
            .Select(n => n!)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        List<string> missingShapes = requiredShapes
            .Where(n => !string.IsNullOrWhiteSpace(n) && !cache.TryGetShape(n!, out _))
            .Select(n => n!)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        List<string> missingHooks = requiredHookTypes
            .Where(n => !string.IsNullOrWhiteSpace(n) && !cache.TryGetHook(n!, out _))
            .Select(n => n!)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (missingBarTypes.Count == 0 && missingShapes.Count == 0 && missingHooks.Count == 0)
            return;

        string resolvedPath = string.IsNullOrWhiteSpace(templateRvtPath)
            ? DefaultTemplateRvtPath
            : templateRvtPath.Trim();

        Document? sourceDoc = null;
        bool openedByUs = false;

        try
        {
            sourceDoc = FindOpenDocument(targetDoc, resolvedPath);
            if (sourceDoc is null)
            {
                if (!File.Exists(resolvedPath))
                {
                    report.Warnings.Add(
                        $"Auto-transfer dilewati: file template .rvt tidak ditemukan di '{resolvedPath}'.");
                    return;
                }

                sourceDoc = OpenTemplateDocument(targetDoc.Application, resolvedPath);
                openedByUs = true;
            }

            var sourceCache = new RebarLookupCache(sourceDoc);
            var idsToCopy = new List<ElementId>();
            var copiedIdsSet = new HashSet<long>();

            foreach (string name in missingBarTypes)
            {
                if (sourceCache.TryGetBarType(name, out RebarBarType? bt) && copiedIdsSet.Add(bt.Id.Value))
                {
                    idsToCopy.Add(bt.Id);
                    report.TransferredBarTypes++;
                    report.TransferredNames.Add($"BarType:{name}");
                }
            }

            foreach (string name in missingShapes)
            {
                if (sourceCache.TryGetShape(name, out RebarShape? shape) && copiedIdsSet.Add(shape.Id.Value))
                {
                    idsToCopy.Add(shape.Id);
                    report.TransferredShapes++;
                    report.TransferredNames.Add($"Shape:{name}");
                }
            }

            foreach (string name in missingHooks)
            {
                if (sourceCache.TryGetHook(name, out RebarHookType? hook) && copiedIdsSet.Add(hook.Id.Value))
                {
                    idsToCopy.Add(hook.Id);
                    report.TransferredHookTypes++;
                    report.TransferredNames.Add($"Hook:{name}");
                }
            }

            if (idsToCopy.Count == 0)
            {
                report.Warnings.Add(
                    $"Auto-transfer: tidak ada tipe rebar yang cocok ditemukan di template '{Path.GetFileName(resolvedPath)}'.");
                return;
            }

            using var tx = new Transaction(targetDoc, "Transfer Rebar Standards");
            tx.Start();
            try
            {
                using var copyOptions = new CopyPasteOptions();
                copyOptions.SetDuplicateTypeNamesHandler(new UseDestinationDuplicateTypeNamesHandler());
                ElementTransformUtils.CopyElements(
                    sourceDoc,
                    idsToCopy,
                    targetDoc,
                    Transform.Identity,
                    copyOptions);
                tx.Commit();
            }
            catch (Exception ex)
            {
                if (tx.HasStarted() && !tx.HasEnded())
                    tx.RollBack();
                report.Warnings.Add($"Gagal menyalin standar rebar dari template: {ex.Message}");
                report.TransferredBarTypes = 0;
                report.TransferredShapes = 0;
                report.TransferredHookTypes = 0;
                report.TransferredNames.Clear();
                return;
            }

            if (report.AnyTransferred)
            {
                report.Warnings.Add(
                    $"Auto-transfer dari '{Path.GetFileName(resolvedPath)}': " +
                    $"{report.TransferredBarTypes} BarType, {report.TransferredShapes} RebarShape, {report.TransferredHookTypes} HookType disalin.");
            }

            cache.Reload(targetDoc);
        }
        catch (Exception ex)
        {
            report.Warnings.Add($"Gagal membuka/membaca template '{resolvedPath}': {ex.Message}");
        }
        finally
        {
            if (openedByUs && sourceDoc is not null && sourceDoc.IsValidObject)
            {
                try
                {
                    sourceDoc.Close(false);
                }
                catch
                {
                    // Ignore close error on background read-only template doc
                }
            }
        }
    }

    private static Document? FindOpenDocument(Document targetDoc, string templatePath)
    {
        string normalizedTarget;
        try
        {
            normalizedTarget = Path.GetFullPath(templatePath);
        }
        catch
        {
            normalizedTarget = templatePath;
        }

        foreach (Document doc in targetDoc.Application.Documents)
        {
            if (doc is null || !doc.IsValidObject || doc.Equals(targetDoc))
                continue;

            string docPath = doc.PathName;
            if (string.IsNullOrWhiteSpace(docPath))
                continue;

            try
            {
                if (string.Equals(Path.GetFullPath(docPath), normalizedTarget, StringComparison.OrdinalIgnoreCase))
                    return doc;
            }
            catch
            {
                if (string.Equals(docPath, templatePath, StringComparison.OrdinalIgnoreCase))
                    return doc;
            }
        }

        return null;
    }

    private static Document OpenTemplateDocument(Application app, string templatePath)
    {
        bool isWorkshared = false;
        try
        {
            BasicFileInfo info = BasicFileInfo.Extract(templatePath);
            isWorkshared = info.IsWorkshared;
        }
        catch
        {
            // Fallback to standard open if BasicFileInfo fails
        }

        if (!isWorkshared)
            return app.OpenDocumentFile(templatePath);

        ModelPath mp = ModelPathUtils.ConvertUserVisiblePathToModelPath(templatePath);
        var openOpts = new OpenOptions
        {
            Audit = false,
            DetachFromCentralOption = DetachFromCentralOption.DetachAndPreserveWorksets
        };
        var wsConfig = new WorksetConfiguration(WorksetConfigurationOption.CloseAllWorksets);
        openOpts.SetOpenWorksetsConfiguration(wsConfig);
        return app.OpenDocumentFile(mp, openOpts);
    }

    private sealed class UseDestinationDuplicateTypeNamesHandler : IDuplicateTypeNamesHandler
    {
        public DuplicateTypeAction OnDuplicateTypeNamesFound(DuplicateTypeNamesHandlerArgs args) =>
            DuplicateTypeAction.UseDestinationTypes;
    }
}
