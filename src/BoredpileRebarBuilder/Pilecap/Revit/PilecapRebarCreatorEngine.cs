using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using BoredpileRebarBuilder.Pilecap.Core;
using BoredpileRebarBuilder.Pilecap.Models;
using BoredpileRebarBuilder.Revit;

namespace BoredpileRebarBuilder.Pilecap.Revit;

/// <summary>
/// Creates, configures layout arrays, excludes cutout bars, tags, and verifies Revit 2025 / 2026 / 2027 rebar elements for pilecaps.
/// </summary>
public sealed class PilecapRebarCreatorEngine
{
    private const double FtToMm = 304.8;
    private const double MmToFt = 1.0 / FtToMm;

    public List<PilecapBuildReport> BuildForPilecaps(
        Document doc,
        IReadOnlyList<PilecapGeometryInfo> pilecaps,
        PilecapRebarConfig config)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(pilecaps);
        ArgumentNullException.ThrowIfNull(config);

        var reports = new List<PilecapBuildReport>(pilecaps.Count);
        var cache = new RebarLookupCache(doc);
        List<View3D> target3dViews = config.Naming.SetUnobscuredInActive3D
            ? CollectTarget3dViews(doc)
            : new List<View3D>();

        using var tg = new TransactionGroup(doc, "Pilecap Rebar Builder");
        tg.Start();

        foreach (PilecapGeometryInfo pc in pilecaps)
        {
            PilecapBuildReport report = BuildSinglePilecap(doc, pc, config, cache, target3dViews);
            reports.Add(report);
        }

        tg.Assimilate();
        return reports;
    }

    private static PilecapBuildReport BuildSinglePilecap(
        Document doc,
        PilecapGeometryInfo pc,
        PilecapRebarConfig config,
        RebarLookupCache cache,
        List<View3D> target3dViews)
    {
        var report = new PilecapBuildReport
        {
            HostId = pc.HostId,
            HostName = pc.HostName
        };

        Element? host = doc.GetElement(new ElementId(pc.HostId));
        if (host is null)
        {
            report.Success = false;
            report.ErrorMessage = $"Elemen host dengan ID {pc.HostId} tidak ditemukan.";
            return report;
        }

        PilecapPlan plan;
        try
        {
            plan = PilecapLayoutCalculator.Calculate(pc, config);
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
            plan.BarSets.Select(s => s.ShapeName),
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

        using var tx = new Transaction(doc, $"Pilecap Rebar - {pc.HostName}");
        try
        {
            tx.Start();

            string commentTag = config.Naming.CommentTagPrefix + pc.HostName;

            if (config.Naming.ReplaceExistingBuilderBars)
            {
                report.DeletedOldSets = DeleteExistingTaggedRebars(doc, host.Id, commentTag);
            }

            var createdRebars = new List<(Rebar Bar, string TypeName)>();
            var barsWithExclusions = new List<(Rebar Bar, List<int> ExcludedIndices)>();

            foreach (PilecapBarSetPlan set in plan.BarSets)
            {
                if (!cache.TryGetBarType(set.BarTypeName, out RebarBarType? barType) ||
                    !cache.TryGetShape(set.ShapeName, out RebarShape? shape))
                {
                    continue;
                }

                if (set.PolylinePoints.Count < 2)
                {
                    report.Warnings.Add($"Skipped '{set.Role}': kurang dari 2 titik polyline.");
                    continue;
                }

                IList<Curve> curves = BuildWorldCurves(pc, set.PolylinePoints);
                if (curves.Count == 0)
                {
                    report.Warnings.Add($"Skipped '{set.Role}': tidak ada segmen kurva yang valid.");
                    continue;
                }

                LocalVector3D wVec = pc.LocalToWorldVector(set.Normal);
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

                Rebar rb = Rebar.CreateFromCurvesAndShape(
                    doc, shape, barType, startHook, endHook, host, worldNormal, curves,
                    startOrient, endOrient);

                // Revit 2025 has no termination rotation angle on creation; apply it right after creation.
                if (startHook is not null && Math.Abs(set.StartHookRotation_deg) > 1e-6)
                    rb.SetHookRotationAngle(set.StartHookRotation_deg * Math.PI / 180.0, 0);
                if (endHook is not null && Math.Abs(set.EndHookRotation_deg) > 1e-6)
                    rb.SetHookRotationAngle(set.EndHookRotation_deg * Math.PI / 180.0, 1);
#else
                var term = new BarTerminationsData(doc);
                ConfigureTerminations(set, cache, term);

                Rebar rb = Rebar.CreateFromCurvesAndShape(doc, shape, barType, host, worldNormal, curves, term);
#endif
                ConfigureLayout(rb, set);
                TagRebar(rb, commentTag, config.Naming, pc.HostName, set.BarTypeName);

                createdRebars.Add((rb, set.BarTypeName));
                if (set.ExcludedBarIndices.Count > 0)
                {
                    barsWithExclusions.Add((rb, set.ExcludedBarIndices));
                }
            }

            doc.Regenerate();

            foreach (var (rb, excluded) in barsWithExclusions)
            {
                int posCount = rb.NumberOfBarPositions;
                foreach (int idx in excluded)
                {
                    if (idx >= 0 && idx < posCount)
                    {
                        rb.SetBarIncluded(false, idx);
                    }
                }
            }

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

    private static List<string> ValidatePlan(PilecapPlan plan, RebarLookupCache cache)
    {
        var errors = new List<string>();
        var checkedBarTypes = new HashSet<string>(StringComparer.Ordinal);
        var checkedShapes = new HashSet<string>(StringComparer.Ordinal);
        var checkedHooks = new HashSet<string>(StringComparer.Ordinal);

        foreach (PilecapBarSetPlan set in plan.BarSets)
        {
            if (checkedBarTypes.Add(set.BarTypeName))
            {
                if (string.IsNullOrWhiteSpace(set.BarTypeName) || !cache.TryGetBarType(set.BarTypeName, out _))
                    errors.Add($"RebarBarType '{set.BarTypeName}' tidak ditemukan di dokumen.");
            }

            if (checkedShapes.Add(set.ShapeName))
            {
                if (string.IsNullOrWhiteSpace(set.ShapeName) || !cache.TryGetShape(set.ShapeName, out _))
                    errors.Add($"RebarShape '{set.ShapeName}' tidak ditemukan di dokumen.");
            }

            if (!string.IsNullOrWhiteSpace(set.StartHookTypeName) && checkedHooks.Add(set.StartHookTypeName))
            {
                if (!cache.TryGetHook(set.StartHookTypeName, out _))
                    errors.Add($"RebarHookType '{set.StartHookTypeName}' tidak ditemukan di dokumen.");
            }

            if (!string.IsNullOrWhiteSpace(set.EndHookTypeName) && checkedHooks.Add(set.EndHookTypeName))
            {
                if (!cache.TryGetHook(set.EndHookTypeName, out _))
                    errors.Add($"RebarHookType '{set.EndHookTypeName}' tidak ditemukan di dokumen.");
            }
        }

        return errors;
    }

    private static IList<Curve> BuildWorldCurves(PilecapGeometryInfo pc, IReadOnlyList<LocalPoint3D> localPoints)
    {
        var curves = new List<Curve>(Math.Max(0, localPoints.Count - 1));
        for (int i = 0; i < localPoints.Count - 1; i++)
        {
            LocalPoint3D wp0 = pc.LocalToWorld(localPoints[i]);
            LocalPoint3D wp1 = pc.LocalToWorld(localPoints[i + 1]);

            var p0 = new XYZ(wp0.X_mm * MmToFt, wp0.Y_mm * MmToFt, wp0.Z_mm * MmToFt);
            var p1 = new XYZ(wp1.X_mm * MmToFt, wp1.Y_mm * MmToFt, wp1.Z_mm * MmToFt);

            if (p0.DistanceTo(p1) <= 1e-6)
                continue;

            curves.Add(Line.CreateBound(p0, p1));
        }

        return curves;
    }

#if REVIT2025
    private static void ResolveTerminations(
        PilecapBarSetPlan set,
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
            cache.TryGetHook(set.StartHookTypeName, out RebarHookType? sh))
        {
            startHook = sh;
            startOrient = set.StartHookOrientation == PilecapHookOrientation.Right
                ? RebarHookOrientation.Right
                : RebarHookOrientation.Left;
        }

        if (!string.IsNullOrWhiteSpace(set.EndHookTypeName) &&
            cache.TryGetHook(set.EndHookTypeName, out RebarHookType? eh))
        {
            endHook = eh;
            endOrient = set.EndHookOrientation == PilecapHookOrientation.Right
                ? RebarHookOrientation.Right
                : RebarHookOrientation.Left;
        }
    }
#else
    private static void ConfigureTerminations(PilecapBarSetPlan set, RebarLookupCache cache, BarTerminationsData term)
    {
        if (!string.IsNullOrWhiteSpace(set.StartHookTypeName) &&
            cache.TryGetHook(set.StartHookTypeName, out RebarHookType? sh))
        {
            term.HookTypeIdAtStart = sh.Id;
            term.TerminationOrientationAtStart = set.StartHookOrientation == PilecapHookOrientation.Right
                ? RebarTerminationOrientation.Right
                : RebarTerminationOrientation.Left;
            if (Math.Abs(set.StartHookRotation_deg) > 1e-6)
            {
                term.TerminationRotationAngleAtStart = set.StartHookRotation_deg * Math.PI / 180.0;
            }
        }

        if (!string.IsNullOrWhiteSpace(set.EndHookTypeName) &&
            cache.TryGetHook(set.EndHookTypeName, out RebarHookType? eh))
        {
            term.HookTypeIdAtEnd = eh.Id;
            term.TerminationOrientationAtEnd = set.EndHookOrientation == PilecapHookOrientation.Right
                ? RebarTerminationOrientation.Right
                : RebarTerminationOrientation.Left;
            if (Math.Abs(set.EndHookRotation_deg) > 1e-6)
            {
                term.TerminationRotationAngleAtEnd = set.EndHookRotation_deg * Math.PI / 180.0;
            }
        }
    }
#endif

    private static void ConfigureLayout(Rebar rb, PilecapBarSetPlan set)
    {
        RebarShapeDrivenAccessor acc = rb.GetShapeDrivenAccessor();
        switch (set.LayoutRule)
        {
            case PilecapLayoutRule.MaximumSpacing:
                acc.SetLayoutAsMaximumSpacing(
                    set.Spacing_mm * MmToFt,
                    set.ArrayLength_mm * MmToFt,
                    set.BarsOnNormalSide,
                    set.IncludeFirstBar,
                    set.IncludeLastBar);
                break;

            case PilecapLayoutRule.FixedNumber:
                acc.SetLayoutAsFixedNumber(
                    Math.Max(1, set.FixedCount),
                    set.ArrayLength_mm * MmToFt,
                    set.BarsOnNormalSide,
                    set.IncludeFirstBar,
                    set.IncludeLastBar);
                break;

            case PilecapLayoutRule.Single:
            default:
                break;
        }
    }

    private static int DeleteExistingTaggedRebars(Document doc, ElementId hostId, string commentTag)
    {
        var toDelete = new List<ElementId>();
        var collector = new FilteredElementCollector(doc).OfClass(typeof(Rebar));

        foreach (Element el in collector)
        {
            if (el is not Rebar rb)
                continue;

            if (rb.GetHostId() != hostId)
                continue;

            string? comment = rb.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS)?.AsString();
            if (string.Equals(comment, commentTag, StringComparison.Ordinal))
            {
                toDelete.Add(rb.Id);
            }
        }

        if (toDelete.Count > 0)
            doc.Delete(toDelete);

        return toDelete.Count;
    }

    private static void TagRebar(Rebar rb, string commentTag, PilecapNamingConfig naming, string hostName, string barMark)
    {
        if (!string.IsNullOrEmpty(commentTag))
            rb.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS)?.Set(commentTag);

        string markToSet = !string.IsNullOrWhiteSpace(barMark) ? barMark : naming.ScheduleMark;
        if (!string.IsNullOrEmpty(markToSet))
            rb.get_Parameter(BuiltInParameter.REBAR_ELEM_SCHEDULE_MARK)?.Set(markToSet);

        if (naming.SetPartitionFromHostName && !string.IsNullOrEmpty(hostName))
            rb.get_Parameter(BuiltInParameter.NUMBER_PARTITION_PARAM)?.Set(hostName);
    }

    private static List<View3D> CollectTarget3dViews(Document doc)
    {
        var views = new List<View3D>();
        var seenIds = new HashSet<long>();

        if (doc.ActiveView is View3D active3d && !active3d.IsTemplate && seenIds.Add(active3d.Id.Value))
            views.Add(active3d);

        var collector = new FilteredElementCollector(doc).OfClass(typeof(View3D));
        foreach (Element el in collector)
        {
            if (el is View3D v3d && !v3d.IsTemplate &&
                string.Equals(v3d.Name, "{3D}", StringComparison.Ordinal) &&
                seenIds.Add(v3d.Id.Value))
            {
                views.Add(v3d);
            }
        }

        return views;
    }
}
