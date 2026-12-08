using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using BoredpileRebarBuilder.Column.Core;
using BoredpileRebarBuilder.Column.Models;
using BoredpileRebarBuilder.Revit;

namespace BoredpileRebarBuilder.Column.Revit;

/// <summary>
/// Creates, configures layout arrays, overrides hook lengths, tags, and verifies Revit 2025 / 2026 / 2027 rebar elements for columns/piers.
/// </summary>
public sealed class ColumnRebarCreatorEngine
{
    private const double FtToMm = 304.8;
    private const double MmToFt = 1.0 / FtToMm;

    public List<ColumnBuildReport> BuildForColumns(
        Document doc,
        IReadOnlyList<ColumnGeometryInfo> columns,
        ColumnRebarConfig config)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(config);

        var reports = new List<ColumnBuildReport>(columns.Count);
        var cache = new RebarLookupCache(doc);
        List<View3D> target3dViews = config.Naming.SetUnobscuredInActive3D
            ? CollectTarget3dViews(doc)
            : new List<View3D>();

        using var tg = new TransactionGroup(doc, "Column Rebar Builder");
        tg.Start();

        foreach (ColumnGeometryInfo col in columns)
        {
            ColumnBuildReport report = BuildSingleColumn(doc, col, config, cache, target3dViews);
            reports.Add(report);
        }

        tg.Assimilate();
        return reports;
    }

    private static ColumnBuildReport BuildSingleColumn(
        Document doc,
        ColumnGeometryInfo col,
        ColumnRebarConfig config,
        RebarLookupCache cache,
        List<View3D> target3dViews)
    {
        var report = new ColumnBuildReport
        {
            HostId = col.HostId,
            HostName = col.HostName
        };

        Element? host = doc.GetElement(new ElementId(col.HostId));
        if (host is null)
        {
            report.Success = false;
            report.ErrorMessage = $"Elemen host dengan ID {col.HostId} tidak ditemukan.";
            return report;
        }

        ColumnPlan plan;
        try
        {
            plan = ColumnLayoutCalculator.Calculate(col, config);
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
            plan.BarSets.Where(s => !s.UseCreateFromCurvesAsStirrupTie).Select(s => s.ShapeName),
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

        using var tx = new Transaction(doc, $"Column Rebar - {col.HostName}");
        try
        {
            tx.Start();

            string commentTag = config.Naming.CommentTagPrefix + col.HostName;

            if (config.Naming.ReplaceExistingBuilderBars)
            {
                report.DeletedOldSets = DeleteExistingTaggedRebars(doc, host.Id, commentTag);
            }

            var createdRebars = new List<(Rebar Bar, string TypeName)>();
            var barsWithHookOverrides = new List<(Rebar Bar, ColumnBarSetPlan Set)>();

            foreach (ColumnBarSetPlan set in plan.BarSets)
            {
                if (!cache.TryGetBarType(set.BarTypeName, out RebarBarType? barType))
                    continue;

                if (set.Segments.Count == 0)
                {
                    report.Warnings.Add($"Skipped '{set.Role}': tidak ada segmen kurva.");
                    continue;
                }

                IList<Curve> curves = BuildWorldCurves(col, set.Segments);
                if (curves.Count == 0)
                {
                    report.Warnings.Add($"Skipped '{set.Role}': tidak ada segmen kurva yang valid.");
                    continue;
                }

                ColumnVector3D wVec = col.LocalToWorldVector(set.Normal);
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

                Rebar rb;
                if (set.UseCreateFromCurvesAsStirrupTie)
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
                    if (!cache.TryGetShape(set.ShapeName, out RebarShape? shape))
                        continue;

                    rb = Rebar.CreateFromCurvesAndShape(
                        doc, shape, barType, startHook, endHook, host, worldNormal, curves,
                        startOrient, endOrient);
                }

                // Revit 2025 has no termination rotation angle on creation; apply it right after creation.
                if (startHook is not null && Math.Abs(set.StartHookRotation_deg) > 1e-6)
                    rb.SetHookRotationAngle(set.StartHookRotation_deg * Math.PI / 180.0, 0);
                if (endHook is not null && Math.Abs(set.EndHookRotation_deg) > 1e-6)
                    rb.SetHookRotationAngle(set.EndHookRotation_deg * Math.PI / 180.0, 1);
#else
                var term = new BarTerminationsData(doc);
                ConfigureTerminations(set, cache, term);

                Rebar rb;
                if (set.UseCreateFromCurvesAsStirrupTie)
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
                    if (!cache.TryGetShape(set.ShapeName, out RebarShape? shape))
                        continue;

                    rb = Rebar.CreateFromCurvesAndShape(doc, shape, barType, host, worldNormal, curves, term);
                }
#endif
                ConfigureLayout(rb, set);
                if (EnableHookLengthOverride(rb, set))
                {
                    barsWithHookOverrides.Add((rb, set));
                }
                TagRebar(rb, commentTag, config.Naming, col.HostName, set.BarTypeName);

                createdRebars.Add((rb, set.BarTypeName));
            }

            doc.Regenerate();

            foreach (var (rb, set) in barsWithHookOverrides)
            {
                ApplyHookOverrideLengths(rb, set);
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

    private static List<string> ValidatePlan(ColumnPlan plan, RebarLookupCache cache)
    {
        var errors = new List<string>();
        var checkedBarTypes = new HashSet<string>(StringComparer.Ordinal);
        var checkedShapes = new HashSet<string>(StringComparer.Ordinal);
        var checkedHooks = new HashSet<string>(StringComparer.Ordinal);

        foreach (ColumnBarSetPlan set in plan.BarSets)
        {
            if (checkedBarTypes.Add(set.BarTypeName))
            {
                if (string.IsNullOrWhiteSpace(set.BarTypeName) || !cache.TryGetBarType(set.BarTypeName, out _))
                    errors.Add($"RebarBarType '{set.BarTypeName}' tidak ditemukan di dokumen.");
            }

            if (!set.UseCreateFromCurvesAsStirrupTie && checkedShapes.Add(set.ShapeName))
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

    private static IList<Curve> BuildWorldCurves(ColumnGeometryInfo col, IReadOnlyList<ColumnCurveSegment> segments)
    {
        var curves = new List<Curve>(segments.Count);
        foreach (ColumnCurveSegment seg in segments)
        {
            XYZ p0 = ToWorldXyz(col, seg.Start);
            XYZ p1 = ToWorldXyz(col, seg.End);

            if (p0.DistanceTo(p1) <= 1e-6)
                continue;

            if (seg.Kind == ColumnCurveKind.Arc && seg.MidPoint.HasValue)
            {
                XYZ pMid = ToWorldXyz(col, seg.MidPoint.Value);
                if (p0.DistanceTo(pMid) > 1e-6 && p1.DistanceTo(pMid) > 1e-6)
                {
                    curves.Add(Arc.Create(p0, p1, pMid));
                    continue;
                }
            }

            curves.Add(Line.CreateBound(p0, p1));
        }

        return curves;
    }

    private static XYZ ToWorldXyz(ColumnGeometryInfo col, ColumnPoint3D localPoint)
    {
        ColumnPoint3D wp = col.LocalToWorld(localPoint);
        return new XYZ(wp.X_mm * MmToFt, wp.Y_mm * MmToFt, wp.Z_mm * MmToFt);
    }

#if REVIT2025
    private static void ResolveTerminations(
        ColumnBarSetPlan set,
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
            startOrient = set.StartHookOrientation == ColumnHookOrientation.Right
                ? RebarHookOrientation.Right
                : RebarHookOrientation.Left;
        }

        if (!string.IsNullOrWhiteSpace(set.EndHookTypeName) &&
            cache.TryGetHook(set.EndHookTypeName, out RebarHookType? eh))
        {
            endHook = eh;
            endOrient = set.EndHookOrientation == ColumnHookOrientation.Right
                ? RebarHookOrientation.Right
                : RebarHookOrientation.Left;
        }
    }
#else
    private static void ConfigureTerminations(ColumnBarSetPlan set, RebarLookupCache cache, BarTerminationsData term)
    {
        if (!string.IsNullOrWhiteSpace(set.StartHookTypeName) &&
            cache.TryGetHook(set.StartHookTypeName, out RebarHookType? sh))
        {
            term.HookTypeIdAtStart = sh.Id;
            term.TerminationOrientationAtStart = set.StartHookOrientation == ColumnHookOrientation.Right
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
            term.TerminationOrientationAtEnd = set.EndHookOrientation == ColumnHookOrientation.Right
                ? RebarTerminationOrientation.Right
                : RebarTerminationOrientation.Left;
            if (Math.Abs(set.EndHookRotation_deg) > 1e-6)
            {
                term.TerminationRotationAngleAtEnd = set.EndHookRotation_deg * Math.PI / 180.0;
            }
        }
    }
#endif

    private static void ConfigureLayout(Rebar rb, ColumnBarSetPlan set)
    {
        RebarShapeDrivenAccessor acc = rb.GetShapeDrivenAccessor();
        switch (set.LayoutRule)
        {
            case ColumnLayoutRule.MaximumSpacing:
                acc.SetLayoutAsMaximumSpacing(
                    set.Spacing_mm * MmToFt,
                    set.ArrayLength_mm * MmToFt,
                    set.BarsOnNormalSide,
                    set.IncludeFirstBar,
                    set.IncludeLastBar);
                break;

            case ColumnLayoutRule.FixedNumber:
                acc.SetLayoutAsFixedNumber(
                    Math.Max(1, set.FixedCount),
                    set.ArrayLength_mm * MmToFt,
                    set.BarsOnNormalSide,
                    set.IncludeFirstBar,
                    set.IncludeLastBar);
                break;

            case ColumnLayoutRule.Single:
            default:
                break;
        }
    }

    private static bool EnableHookLengthOverride(Rebar rb, ColumnBarSetPlan set)
    {
        if (!set.OverrideHookLengths)
            return false;

        Parameter? overrideParam = rb.LookupParameter("Override Hook Lengths");
        if (overrideParam is null || overrideParam.IsReadOnly)
            return false;

        overrideParam.Set(1);
        return true;
    }

    private static void ApplyHookOverrideLengths(Rebar rb, ColumnBarSetPlan set)
    {
        if (set.StartHookLength_mm > 0)
        {
            Parameter? paramA = rb.LookupParameter("A");
            if (paramA is not null && !paramA.IsReadOnly && paramA.StorageType == StorageType.Double)
                paramA.Set(set.StartHookLength_mm * MmToFt);
        }

        if (set.EndHookLength_mm > 0)
        {
            Parameter? paramC = rb.LookupParameter("C");
            if (paramC is not null && !paramC.IsReadOnly && paramC.StorageType == StorageType.Double)
                paramC.Set(set.EndHookLength_mm * MmToFt);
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

    private static void TagRebar(Rebar rb, string commentTag, ColumnNamingConfig naming, string hostName, string barMark)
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
