using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using BoredpileRebarBuilder.PedestalLrb.Core;
using BoredpileRebarBuilder.PedestalLrb.Models;
using BoredpileRebarBuilder.Revit;

namespace BoredpileRebarBuilder.PedestalLrb.Revit;

/// <summary>
/// Creates, configures layout arrays, tags, and verifies Revit 2025 / 2026 / 2027 rebar elements for Pedestal LRB hosts.
/// </summary>
public sealed class PedestalLrbRebarCreatorEngine
{
    private const double FtToMm = 304.8;
    private const double MmToFt = 1.0 / FtToMm;

    public List<PedestalLrbBuildReport> BuildForPedestals(
        Document doc,
        IReadOnlyList<PedestalLrbGeometryInfo> pedestals,
        PedestalLrbRebarConfig config)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(pedestals);
        ArgumentNullException.ThrowIfNull(config);

        var reports = new List<PedestalLrbBuildReport>(pedestals.Count);
        var cache = new RebarLookupCache(doc);
        List<View3D> target3dViews = config.Naming.SetUnobscuredInActive3D
            ? CollectTarget3dViews(doc)
            : new List<View3D>();

        using var tg = new TransactionGroup(doc, "Pedestal LRB Rebar Builder");
        tg.Start();

        foreach (PedestalLrbGeometryInfo ped in pedestals)
        {
            reports.Add(BuildSinglePedestal(doc, ped, config, cache, target3dViews));
        }

        tg.Assimilate();
        return reports;
    }

    private static PedestalLrbBuildReport BuildSinglePedestal(
        Document doc,
        PedestalLrbGeometryInfo ped,
        PedestalLrbRebarConfig config,
        RebarLookupCache cache,
        List<View3D> target3dViews)
    {
        var report = new PedestalLrbBuildReport
        {
            HostId = ped.HostId,
            HostName = ped.HostName
        };

        Element? host = doc.GetElement(new ElementId(ped.HostId));
        if (host is null)
        {
            report.Success = false;
            report.ErrorMessage = $"Elemen host dengan ID {ped.HostId} tidak ditemukan.";
            return report;
        }

        PedestalLrbPlan plan;
        try
        {
            plan = PedestalLrbLayoutCalculator.Calculate(ped, config);
        }
        catch (Exception ex)
        {
            report.Success = false;
            report.ErrorMessage = ex.Message;
            return report;
        }

        report.ExpectedSets = plan.TotalSets;
        report.ExpectedBars = plan.TotalBars;
        report.Warnings.AddRange(plan.Warnings);

        RebarStandardTransferService.EnsureRequiredStandards(
            doc,
            cache,
            plan.BarSets.Select(s => s.BarTypeName),
            Array.Empty<string>(),
            plan.BarSets.SelectMany(s => new[] { s.StartHookTypeName, s.EndHookTypeName }),
            config.AutoTransferMissingStandards,
            config.StandardTemplateRvtPath,
            out RebarTransferReport transferReport);
        report.Warnings.AddRange(transferReport.Warnings);

        List<string> validationErrors = ValidatePlan(plan, cache);
        if (validationErrors.Count > 0)
        {
            report.Success = false;
            report.ErrorMessage = string.Join(" | ", validationErrors);
            return report;
        }

        using var tx = new Transaction(doc, $"Pedestal LRB Rebar - {ped.HostName}");
        try
        {
            tx.Start();

            string commentTag = config.Naming.CommentTagPrefix + ped.HostName;
            if (config.Naming.ReplaceExistingBuilderBars)
            {
                report.DeletedOldSets = DeleteExistingTaggedRebars(doc, host.Id, commentTag);
            }

            var createdRebars = new List<(Rebar Bar, string TypeName)>();

            foreach (PedestalLrbBarSetPlan set in plan.BarSets)
            {
                if (!cache.TryGetBarType(set.BarTypeName, out RebarBarType? barType) || barType is null)
                    continue;

                IList<Curve> curves = BuildWorldCurves(ped, set.Segments);
                if (curves.Count == 0)
                {
                    report.Warnings.Add($"Skipped '{set.Role}': tidak ada segmen kurva yang valid.");
                    continue;
                }

                PedestalLrbVector3D wVec = ped.LocalToWorldVector(set.Normal);
                XYZ worldNormal = new XYZ(wVec.X, wVec.Y, wVec.Z);
                if (worldNormal.IsZeroLength())
                {
                    report.Warnings.Add($"Skipped '{set.Role}': vektor normal tidak valid.");
                    continue;
                }
                worldNormal = worldNormal.Normalize();

#if REVIT2025
                ResolveTerminations(
                    set,
                    cache,
                    out RebarHookType? startHook,
                    out RebarHookType? endHook,
                    out RebarHookOrientation startOrient,
                    out RebarHookOrientation endOrient);

                Rebar? rb;
                if (set.IsStirrupTie)
                {
                    rb = Rebar.CreateFromCurves(
                        doc,
                        RebarStyle.StirrupTie,
                        barType,
                        startHook,
                        endHook,
                        host,
                        worldNormal,
                        curves,
                        startOrient,
                        endOrient,
                        true,
                        true);
                }
                else
                {
                    rb = Rebar.CreateFromCurves(
                        doc,
                        RebarStyle.Standard,
                        barType,
                        startHook,
                        endHook,
                        host,
                        worldNormal,
                        curves,
                        startOrient,
                        endOrient,
                        true,
                        true);
                }

                // Revit 2025 has no termination rotation angle on creation; apply it right after creation.
                if (rb is not null)
                {
                    if (startHook is not null && Math.Abs(set.StartHookRotation_deg) > 1e-6)
                        rb.SetHookRotationAngle(set.StartHookRotation_deg * Math.PI / 180.0, 0);
                    if (endHook is not null && Math.Abs(set.EndHookRotation_deg) > 1e-6)
                        rb.SetHookRotationAngle(set.EndHookRotation_deg * Math.PI / 180.0, 1);
                }
#else
                var term = new BarTerminationsData(doc);
                ConfigureTerminations(set, cache, term);

                Rebar? rb;
                if (set.IsStirrupTie)
                {
                    rb = Rebar.CreateFromCurves(
                        doc,
                        RebarStyle.StirrupTie,
                        barType,
                        host,
                        worldNormal,
                        curves,
                        term,
                        true,
                        true);
                }
                else
                {
                    rb = Rebar.CreateFromCurves(
                        doc,
                        RebarStyle.Standard,
                        barType,
                        host,
                        worldNormal,
                        curves,
                        term,
                        true,
                        true);
                }
#endif

                if (rb is null)
                {
                    throw new InvalidOperationException($"Revit mengembalikan null saat membuat rebar '{set.Role}' ({set.BarTypeName}).");
                }

                ConfigureLayout(rb, set);
                TagRebar(rb, commentTag, config.Naming, set.BarTypeName);
                createdRebars.Add((rb, set.BarTypeName));
            }

            doc.Regenerate();

            if (target3dViews.Count > 0)
            {
                foreach (var (rb, _) in createdRebars)
                {
                    foreach (View3D v3d in target3dViews)
                    {
                        rb.SetUnobscuredInView(v3d, true);
                    }
                }

                if (config.Naming.Create3DColorFilters && config.MarkConfigs is { Count: > 0 })
                {
                    Rebar3DFilterService.Apply3DColorFilters(doc, target3dViews, config.MarkConfigs.Values);
                }
            }

            tx.Commit();

            report.Success = true;
            report.CreatedSets = createdRebars.Count;

            int totalBars = 0;
            foreach (var (rb, typeName) in createdRebars)
            {
                int qty = rb.Quantity;
                totalBars += qty;
                report.CreatedByType[typeName] = report.CreatedByType.GetValueOrDefault(typeName) + qty;
            }
            report.TotalBars = totalBars;
        }
        catch (Exception ex)
        {
            if (tx.HasStarted() && !tx.HasEnded())
                tx.RollBack();

            report.Success = false;
            report.ErrorMessage = ex.Message;
        }

        return report;
    }

    private static List<string> ValidatePlan(PedestalLrbPlan plan, RebarLookupCache cache)
    {
        var errors = new List<string>();
        var checkedTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var checkedHooks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (PedestalLrbBarSetPlan set in plan.BarSets)
        {
            if (checkedTypes.Add(set.BarTypeName) && !cache.TryGetBarType(set.BarTypeName, out _))
                errors.Add($"RebarBarType '{set.BarTypeName}' tidak ditemukan di dokumen.");

            if (!string.IsNullOrWhiteSpace(set.StartHookTypeName) &&
                checkedHooks.Add(set.StartHookTypeName) &&
                !cache.TryGetHook(set.StartHookTypeName, out _))
            {
                errors.Add($"RebarHookType '{set.StartHookTypeName}' tidak ditemukan di dokumen.");
            }

            if (!string.IsNullOrWhiteSpace(set.EndHookTypeName) &&
                checkedHooks.Add(set.EndHookTypeName) &&
                !cache.TryGetHook(set.EndHookTypeName, out _))
            {
                errors.Add($"RebarHookType '{set.EndHookTypeName}' tidak ditemukan di dokumen.");
            }
        }

        return errors;
    }

    private static IList<Curve> BuildWorldCurves(PedestalLrbGeometryInfo ped, IReadOnlyList<PedestalLrbSegment> segments)
    {
        var curves = new List<Curve>(segments.Count);
        foreach (PedestalLrbSegment seg in segments)
        {
            var (x0, y0, z0) = ped.LocalToWorldFeet(seg.Start);
            var (x1, y1, z1) = ped.LocalToWorldFeet(seg.End);
            var p0 = new XYZ(x0, y0, z0);
            var p1 = new XYZ(x1, y1, z1);
            if (p0.DistanceTo(p1) > 1e-4)
                curves.Add(Line.CreateBound(p0, p1));
        }
        return curves;
    }

#if REVIT2025
    private static void ResolveTerminations(
        PedestalLrbBarSetPlan set,
        RebarLookupCache cache,
        out RebarHookType? startHook,
        out RebarHookType? endHook,
        out RebarHookOrientation startOrient,
        out RebarHookOrientation endOrient)
    {
        startHook = null;
        endHook = null;
        startOrient = RebarHookOrientation.Left;
        endOrient = RebarHookOrientation.Left;

        if (!string.IsNullOrWhiteSpace(set.StartHookTypeName) &&
            cache.TryGetHook(set.StartHookTypeName, out RebarHookType? startHookType) &&
            startHookType is not null)
        {
            startHook = startHookType;
            startOrient = set.StartHookOrientation == PedestalLrbHookOrientation.Left
                ? RebarHookOrientation.Left
                : RebarHookOrientation.Right;
        }

        if (!string.IsNullOrWhiteSpace(set.EndHookTypeName) &&
            cache.TryGetHook(set.EndHookTypeName, out RebarHookType? endHookType) &&
            endHookType is not null)
        {
            endHook = endHookType;
            endOrient = set.EndHookOrientation == PedestalLrbHookOrientation.Left
                ? RebarHookOrientation.Left
                : RebarHookOrientation.Right;
        }
    }
#else
    private static void ConfigureTerminations(PedestalLrbBarSetPlan set, RebarLookupCache cache, BarTerminationsData term)
    {
        if (!string.IsNullOrWhiteSpace(set.StartHookTypeName) &&
            cache.TryGetHook(set.StartHookTypeName, out RebarHookType? startHook) &&
            startHook is not null)
        {
            term.HookTypeIdAtStart = startHook.Id;
            term.TerminationOrientationAtStart = set.StartHookOrientation == PedestalLrbHookOrientation.Left
                ? RebarTerminationOrientation.Left
                : RebarTerminationOrientation.Right;
            if (Math.Abs(set.StartHookRotation_deg) > 1e-6)
                term.TerminationRotationAngleAtStart = set.StartHookRotation_deg * Math.PI / 180.0;
        }

        if (!string.IsNullOrWhiteSpace(set.EndHookTypeName) &&
            cache.TryGetHook(set.EndHookTypeName, out RebarHookType? endHook) &&
            endHook is not null)
        {
            term.HookTypeIdAtEnd = endHook.Id;
            term.TerminationOrientationAtEnd = set.EndHookOrientation == PedestalLrbHookOrientation.Left
                ? RebarTerminationOrientation.Left
                : RebarTerminationOrientation.Right;
            if (Math.Abs(set.EndHookRotation_deg) > 1e-6)
                term.TerminationRotationAngleAtEnd = set.EndHookRotation_deg * Math.PI / 180.0;
        }
    }
#endif

    private static void ConfigureLayout(Rebar rb, PedestalLrbBarSetPlan set)
    {
        RebarShapeDrivenAccessor acc = rb.GetShapeDrivenAccessor();
        if (set.Quantity <= 1)
        {
            acc.SetLayoutAsSingle();
            return;
        }

        if (set.LayoutRule == PedestalLrbLayoutRule.NumberWithSpacing)
        {
            acc.SetLayoutAsNumberWithSpacing(set.Quantity, set.Spacing_mm * MmToFt, true, true, true);
        }
        else
        {
            acc.SetLayoutAsFixedNumber(set.Quantity, set.ArrayLength_mm * MmToFt, true, true, true);
        }
    }

    private static void TagRebar(Rebar rb, string commentTag, PedestalLrbNamingConfig naming, string barMark)
    {
        Parameter? comments = rb.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS);
        if (comments is not null && !comments.IsReadOnly)
            comments.Set(commentTag);

        string markToSet = !string.IsNullOrWhiteSpace(barMark) ? barMark : naming.ScheduleMark;
        if (!string.IsNullOrWhiteSpace(markToSet))
        {
            Parameter? mark = rb.get_Parameter(BuiltInParameter.REBAR_ELEM_SCHEDULE_MARK)
                ?? rb.LookupParameter("Schedule Mark");
            if (mark is not null && !mark.IsReadOnly)
                mark.Set(markToSet);
        }
    }

    private static int DeleteExistingTaggedRebars(Document doc, ElementId hostId, string commentTag)
    {
        var toDelete = new List<ElementId>();
        var collector = new FilteredElementCollector(doc)
            .OfClass(typeof(Rebar))
            .Cast<Rebar>();

        foreach (Rebar rb in collector)
        {
            if (rb.GetHostId() != hostId)
                continue;

            Parameter? comments = rb.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS);
            string? val = comments?.AsString();
            if (string.Equals(val, commentTag, StringComparison.Ordinal))
                toDelete.Add(rb.Id);
        }

        if (toDelete.Count > 0)
            doc.Delete(toDelete);

        return toDelete.Count;
    }

    private static List<View3D> CollectTarget3dViews(Document doc)
    {
        var views = new List<View3D>();
        if (doc.ActiveView is View3D active3d && !active3d.IsTemplate)
        {
            views.Add(active3d);
            return views;
        }

        View3D? default3d = new FilteredElementCollector(doc)
            .OfClass(typeof(View3D))
            .Cast<View3D>()
            .FirstOrDefault(v => !v.IsTemplate && string.Equals(v.Name, "{3D}", StringComparison.OrdinalIgnoreCase));

        if (default3d is not null)
            views.Add(default3d);

        return views;
    }
}
