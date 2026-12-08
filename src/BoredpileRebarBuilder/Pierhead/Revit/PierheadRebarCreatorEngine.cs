using System.Diagnostics;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using BoredpileRebarBuilder.Pierhead.Models;

namespace BoredpileRebarBuilder.Pierhead.Revit;

/// <summary>
/// Creates, optimizes hook orientations, tags, colors, and verifies Revit 2025 / 2026 / 2027 rebar sets for pierheads.
/// </summary>
public sealed class PierheadRebarCreatorEngine
{
    private const double FtToMm = 304.8;
    private const double MmToFt = 1.0 / FtToMm;
    private const string CommentPrefix = "PHBuilder:";

    public PierheadBuildReport Build(
        Document doc,
        Element host,
        PierheadGeometryInfo geom,
        PierheadRebarConfig cfg,
        PierheadPlan plan)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(geom);
        ArgumentNullException.ThrowIfNull(cfg);
        ArgumentNullException.ThrowIfNull(plan);

        return BuildBatch(doc, new[] { (host, geom, cfg, plan) });
    }

    public PierheadBuildReport BuildBatch(
        Document doc,
        IReadOnlyList<(Element host, PierheadGeometryInfo geom, PierheadRebarConfig cfg, PierheadPlan plan)> items)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(items);

        var report = new PierheadBuildReport();
        if (items.Count == 0)
        {
            report.Success = false;
            report.ErrorMessage = "Tidak ada pierhead yang diproses.";
            return report;
        }

        // 1. Pre-transaction: auto-fix GenericModel CanHostRebar if enabled (deduplicated by Family Id)
        var fixedFamilyIds = new HashSet<long>();
        foreach (var (host, _, cfg, _) in items)
        {
            if (cfg.EnableCanHostRebarAutoFix)
            {
                TryAutoFixCanHostRebar(doc, host, fixedFamilyIds, report.Warnings);
            }
        }

        View3D? activeView3D = doc.ActiveView as View3D;
        if (activeView3D is not null && activeView3D.IsTemplate)
            activeView3D = null;

        using var tg = new TransactionGroup(doc, "Pierhead Rebar Builder");
        tg.Start();

        bool filtersApplied = false;

        foreach (var (host, geom, cfg, plan) in items)
        {
            PierheadPierResult pierResult = BuildSinglePierhead(doc, host, geom, cfg, plan, activeView3D, !filtersApplied);
            if (pierResult.Success && cfg.Create3DColorFilters && activeView3D is not null)
                filtersApplied = true;

            report.AddPierResult(pierResult);
        }

        tg.Assimilate();
        return report;
    }

    private static PierheadPierResult BuildSinglePierhead(
        Document doc,
        Element host,
        PierheadGeometryInfo geom,
        PierheadRebarConfig cfg,
        PierheadPlan plan,
        View3D? activeView3D,
        bool create3DFilters)
    {
        var sw = Stopwatch.StartNew();
        var result = new PierheadPierResult
        {
            HostId = host.Id.Value,
            HostName = geom.HostName,
            PierTag = geom.PierTag,
            PresetName = cfg.PresetName
        };
        result.Warnings.AddRange(plan.Warnings);

        RebarHostData? hostData = RebarHostData.GetRebarHostData(host);
        if (hostData is null || !hostData.IsValidHost())
        {
            result.Success = false;
            result.ErrorMessage = $"Elemen '{geom.HostName}' (ID {host.Id.Value}) bukan host rebar yang valid (CanHostRebar = false).";
            sw.Stop();
            result.ElapsedMs = sw.ElapsedMilliseconds;
            return result;
        }

        using var tx = new Transaction(doc, $"Pierhead Rebar - {geom.PierTag}");
        try
        {
            tx.Start();

            // Find hook types filtered by expected RebarStyle (prevents StirrupTie/Standard mismatch)
            RebarHookType? hStir135 = FindHookType(doc, cfg.Stirrup135HookName, RebarStyle.StirrupTie);
            RebarHookType? hStd135 = FindHookType(doc, cfg.Standard135HookName, RebarStyle.Standard);

            // Ensure all 18 RebarBarTypes exist and configure diameters + hook length overrides
            Dictionary<string, RebarBarType> barTypesByMark = EnsureMarkBarTypes(doc, cfg, hStir135, hStd135);

            // Idempotency: delete existing PHBuilder: rebars on this host
            result.DeletedSets = DeleteExistingBuilderRebars(doc, host.Id);

            var created = new List<(Rebar Bar, PierheadRebarSetSpec Spec)>();

            foreach (PierheadRebarSetSpec spec in plan.Sets)
            {
                if (spec.Curves.Count == 0)
                {
                    result.Warnings.Add($"Skipped {spec.Mark}: kurva kosong.");
                    continue;
                }

                if (!barTypesByMark.TryGetValue(spec.Mark, out RebarBarType? barType))
                {
                    result.Warnings.Add($"Skipped {spec.Mark}: RebarBarType tidak ditemukan.");
                    continue;
                }

                RebarStyle style = spec.Style == PierheadBarStyle.StirrupTie
                    ? RebarStyle.StirrupTie
                    : RebarStyle.Standard;

                Rebar? rb = CreateRebarSet(doc, host, geom, spec, barType, style);
                if (rb is null)
                {
                    result.Warnings.Add($"Skipped {spec.Mark}: gagal membuat kurva rebar.");
                    continue;
                }

                // Hook orientation optimization (Left/Right x 0/PI)
                if (spec.HookKind != PierheadHookKind.None)
                {
                    RebarHookType? hookType = spec.HookKind == PierheadHookKind.Stirrup135 ? hStir135 : hStd135;
                    if (hookType is not null)
                    {
                        OptimizeHookOrientations(doc, rb, geom, cfg, spec, hookType.Id);
                    }
                    else
                    {
                        result.Warnings.Add($"{spec.Mark}: RebarHookType tidak ditemukan untuk {spec.HookKind}.");
                    }
                }

                // Tagging & 3D visibility
                rb.get_Parameter(BuiltInParameter.NUMBER_PARTITION_PARAM)?.Set(cfg.PartitionPrefix + geom.PierTag);
                rb.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS)?.Set($"{CommentPrefix}{geom.HostName}:{spec.Mark}");
                rb.get_Parameter(BuiltInParameter.REBAR_ELEM_SCHEDULE_MARK)?.Set(spec.Mark);

                if (activeView3D is not null)
                    rb.SetUnobscuredInView(activeView3D, true);

                created.Add((rb, spec));
            }

            doc.Regenerate();

            if (create3DFilters && cfg.Create3DColorFilters && activeView3D is not null)
            {
                Apply3DColorFilters(doc, activeView3D, cfg);
            }

            // Post-build read-back verification (actual quantities, centerline weight, clear cover)
            VerifyCreatedRebars(geom, cfg, created, result);

            tx.Commit();
            result.Success = true;
        }
        catch (Exception ex)
        {
            if (tx.HasStarted() && !tx.HasEnded())
                tx.RollBack();

            result.Success = false;
            result.ErrorMessage = ex.Message;
        }

        sw.Stop();
        result.ElapsedMs = sw.ElapsedMilliseconds;
        return result;
    }

    private static Rebar? CreateRebarSet(
        Document doc,
        Element host,
        PierheadGeometryInfo geom,
        PierheadRebarSetSpec spec,
        RebarBarType barType,
        RebarStyle style)
    {
        XYZ worldNorm = ToWorldUnitVector(geom, spec.NormalDir);
        if (worldNorm.IsZeroLength())
            return null;

        if (spec.Kind == PierheadSetKind.Varying)
        {
            var curveLoops = new List<IList<Curve>>(spec.Curves.Count);
            foreach (PierheadBarCurve barCurve in spec.Curves)
            {
                IList<Curve> loop = BuildWorldCurves(geom, barCurve);
                if (loop.Count > 0)
                    curveLoops.Add(loop);
            }

            if (curveLoops.Count == 0)
                return null;

#if REVIT2025
            // Revit 2025 has no RebarStyle overload for free-form creation; the style is inferred
            // from the bar type and the supplied curves.
            Rebar? rb = Rebar.CreateFreeForm(doc, barType, host, curveLoops, out _);
            if (rb is null)
                return null;

            // RebarFreeFormAccessor.SetTerminationPlaneNormalForBarIndex does not exist in Revit 2025.
            return rb;
#else
            RebarFreeFormCreationResult freeFormResult = Rebar.CreateFreeForm(doc, barType, host, curveLoops, style);
            Rebar? rb = freeFormResult.Rebar;
            if (rb is null)
                return null;

            RebarFreeFormAccessor ffAcc = rb.GetFreeFormAccessor();
            for (int i = 0; i < curveLoops.Count; i++)
            {
                ffAcc.SetTerminationPlaneNormalForBarIndex(0, i, worldNorm);
                ffAcc.SetTerminationPlaneNormalForBarIndex(1, i, worldNorm);
            }
            return rb;
#endif
        }
        else
        {
            IList<Curve> curves = BuildWorldCurves(geom, spec.Curves[0]);
            if (curves.Count == 0)
                return null;

#if REVIT2025
            Rebar rb = Rebar.CreateFromCurves(
                doc, style, barType, null, null, host, worldNorm, curves,
                RebarHookOrientation.Left, RebarHookOrientation.Left, true, true);
#else
            var term = new BarTerminationsData(doc);
            Rebar rb = Rebar.CreateFromCurves(doc, style, barType, host, worldNorm, curves, term, true, true);
#endif

            if (spec.Kind == PierheadSetKind.Uniform && spec.ArrayCount > 1 && spec.ArrayLength_mm > 1.0)
            {
                RebarShapeDrivenAccessor acc = rb.GetShapeDrivenAccessor();
                acc.SetLayoutAsFixedNumber(
                    spec.ArrayCount,
                    spec.ArrayLength_mm * MmToFt,
                    true,
                    true,
                    true);
            }

            return rb;
        }
    }

    private static void OptimizeHookOrientations(
        Document doc,
        Rebar rb,
        PierheadGeometryInfo geom,
        PierheadRebarConfig cfg,
        PierheadRebarSetSpec spec,
        ElementId hookId)
    {
        rb.SetHookTypeId(0, hookId);
        rb.SetHookTypeId(1, hookId);

        double barRadiusMm = spec.Diameter_mm * 0.5;
        PierheadBarCurve refCurve = spec.Curves[0];
        Point3Mm baseP0 = refCurve.Points[0];
        Point3Mm baseP1 = refCurve.Points[^1];

        OptimizeSingleEnd(doc, rb, geom, cfg, spec, end: 0, basePt: baseP0, inwardTarget: spec.InwardTarget0, barRadiusMm);
        OptimizeSingleEnd(doc, rb, geom, cfg, spec, end: 1, basePt: baseP1, inwardTarget: spec.InwardTarget1, barRadiusMm);
    }

    private static void OptimizeSingleEnd(
        Document doc,
        Rebar rb,
        PierheadGeometryInfo geom,
        PierheadRebarConfig cfg,
        PierheadRebarSetSpec spec,
        int end,
        Point3Mm basePt,
        Point3Mm inwardTarget,
        double barRadiusMm)
    {
#if REVIT2025
        RebarHookOrientation[] orientations = { RebarHookOrientation.Left, RebarHookOrientation.Right };
#else
        RebarTerminationOrientation[] orientations = { RebarTerminationOrientation.Left, RebarTerminationOrientation.Right };
#endif
        double[] rotations = { 0.0, Math.PI };

        var bestOrient = orientations[0];
        double bestRot = 0.0;
        double bestScore = double.NegativeInfinity;

        foreach (var orient in orientations)
        {
            foreach (double rot in rotations)
            {
#if REVIT2025
                rb.SetHookOrientation(end, orient);
                rb.SetHookRotationAngle(rot, end);
#else
                rb.SetTerminationOrientation(end, orient);
                rb.SetTerminationRotationAngle(end, rot);
#endif
                doc.Regenerate();

                IList<Curve> centerlines = rb.GetCenterlineCurves(false, false, false, MultiplanarOption.IncludeAllMultiplanarCurves, 0);
                if (centerlines.Count == 0)
                    continue;

                double minCover = double.PositiveInfinity;
                foreach (Curve c in centerlines)
                {
                    for (int s = 0; s <= 2; s++)
                    {
                        XYZ wPt = c.Evaluate(s * 0.5, true);
                        Point3Mm lp = WorldToLocalMm(geom, wPt);
                        double cov = geom.ClearCoverMm(lp.X, lp.Y, lp.Z, barRadiusMm);
                        if (cov < minCover)
                            minCover = cov;
                    }
                }

                XYZ hookTipWorld = end == 0
                    ? centerlines[0].GetEndPoint(0)
                    : centerlines[^1].GetEndPoint(1);
                Point3Mm hookTipLocal = WorldToLocalMm(geom, hookTipWorld);
                Point3Mm hookVec = hookTipLocal - basePt;

                double inwardDist = hookTipLocal.DistanceTo(inwardTarget);
                bool coverOk = minCover >= cfg.Cover_mm - 1.0;

                double score = 0.0;
                if (coverOk)
                    score += 1_000_000.0;
                score += minCover * 100.0;

                if (spec.PreferredHookYSign != 0 && hookVec.Y * spec.PreferredHookYSign > 1e-3)
                    score += 500_000.0;

                score -= inwardDist;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestOrient = orient;
                    bestRot = rot;
                }
            }
        }

#if REVIT2025
        rb.SetHookOrientation(end, bestOrient);
        rb.SetHookRotationAngle(bestRot, end);
#else
        rb.SetTerminationOrientation(end, bestOrient);
        rb.SetTerminationRotationAngle(end, bestRot);
#endif
    }

    private static void VerifyCreatedRebars(
        PierheadGeometryInfo geom,
        PierheadRebarConfig cfg,
        List<(Rebar Bar, PierheadRebarSetSpec Spec)> created,
        PierheadPierResult result)
    {
        int totalBars = 0;
        int varyingSets = 0;
        double totalKg = 0.0;
        double minCoverMm = double.PositiveInfinity;
        int coverViolations = 0;

        foreach (var (rb, spec) in created)
        {
            int qty = rb.Quantity;
            totalBars += qty;
            if (spec.Kind == PierheadSetKind.Varying)
                varyingSets++;

            double barRadiusMm = spec.Diameter_mm * 0.5;
            int numPos = Math.Max(1, rb.NumberOfBarPositions);

            if (spec.Kind == PierheadSetKind.Varying)
            {
                for (int i = 0; i < numPos; i++)
                {
                    IList<Curve> cl = rb.GetCenterlineCurves(false, false, false, MultiplanarOption.IncludeAllMultiplanarCurves, i);
                    totalKg += ComputeCurveListWeightKg(cl, spec.UnitMassKgPerM);
                    CheckCurveListCover(geom, cfg, cl, barRadiusMm, ref minCoverMm, ref coverViolations);
                }
            }
            else
            {
                IList<Curve> cl = rb.GetCenterlineCurves(false, false, false, MultiplanarOption.IncludeAllMultiplanarCurves, 0);
                totalKg += ComputeCurveListWeightKg(cl, spec.UnitMassKgPerM) * qty;

                int step = Math.Max(1, numPos / 3);
                for (int i = 0; i < numPos; i += step)
                {
                    IList<Curve> sampleCl = i == 0
                        ? cl
                        : rb.GetCenterlineCurves(false, false, false, MultiplanarOption.IncludeAllMultiplanarCurves, i);
                    CheckCurveListCover(geom, cfg, sampleCl, barRadiusMm, ref minCoverMm, ref coverViolations);
                }
            }
        }

        result.CreatedSets = created.Count;
        result.VaryingSets = varyingSets;
        result.CreatedBars = totalBars;
        result.EstimatedTotalKg = totalKg;
        result.MinCoverMm = double.IsPositiveInfinity(minCoverMm) ? 0.0 : minCoverMm;

        if (coverViolations > 0)
        {
            result.Warnings.Add($"Terdeteksi {coverViolations} titik pelanggaran selimut beton (< {cfg.Cover_mm:F0} mm), min cover = {result.MinCoverMm:F1} mm.");
        }
    }

    private static double ComputeCurveListWeightKg(IList<Curve> curves, double unitMassKgPerM)
    {
        double lenFt = 0.0;
        foreach (Curve c in curves)
        {
            lenFt += c.Length;
        }
        return (lenFt * FtToMm / 1000.0) * unitMassKgPerM;
    }

    private static void CheckCurveListCover(
        PierheadGeometryInfo geom,
        PierheadRebarConfig cfg,
        IList<Curve> curves,
        double barRadiusMm,
        ref double minCoverMm,
        ref int violations)
    {
        foreach (Curve c in curves)
        {
            for (int s = 0; s <= 2; s++)
            {
                XYZ wPt = c.Evaluate(s * 0.5, true);
                Point3Mm lp = WorldToLocalMm(geom, wPt);
                double cov = geom.ClearCoverMm(lp.X, lp.Y, lp.Z, barRadiusMm);
                if (cov < minCoverMm)
                    minCoverMm = cov;
                if (cov < cfg.Cover_mm - 0.5)
                    violations++;
            }
        }
    }

    private static Dictionary<string, RebarBarType> EnsureMarkBarTypes(
        Document doc,
        PierheadRebarConfig cfg,
        RebarHookType? hStir135,
        RebarHookType? hStd135)
    {
        var existing = new FilteredElementCollector(doc)
            .OfClass(typeof(RebarBarType))
            .Cast<RebarBarType>()
            .ToList();

        var byName = new Dictionary<string, RebarBarType>(StringComparer.OrdinalIgnoreCase);
        foreach (RebarBarType bt in existing)
        {
            if (!string.IsNullOrWhiteSpace(bt.Name))
                byName.TryAdd(bt.Name, bt);
        }

        RebarBarType? templateD19 = FindNearestBarType(existing, cfg.D19_mm);
        RebarBarType? templateD32 = FindNearestBarType(existing, cfg.D32_mm);

        var result = new Dictionary<string, RebarBarType>(StringComparer.OrdinalIgnoreCase);

        foreach (PierheadMarkConfig mc in cfg.MarkConfigs.Values)
        {
            if (!mc.Enabled)
                continue;

            bool isD32 = mc.Diameter_mm >= 25.0;
            double diamMm = isD32 ? cfg.D32_mm : cfg.D19_mm;

            if (!byName.TryGetValue(mc.Mark, out RebarBarType? barType))
            {
                RebarBarType? src = isD32 ? (templateD32 ?? templateD19) : (templateD19 ?? templateD32);
                if (src is null)
                    continue;

                barType = src.Duplicate(mc.Mark) as RebarBarType;
                if (barType is null)
                    continue;

                byName[mc.Mark] = barType;
            }

            SetDiameterSafe(barType, diamMm * MmToFt);

            if (!isD32 && hStir135 is not null)
            {
                try
                {
                    if (cfg.D19SeismicHookLength_mm > 0)
                    {
                        barType.SetAutoCalcHookLengths(hStir135.Id, false);
                        barType.SetHookLength(hStir135.Id, cfg.D19SeismicHookLength_mm * MmToFt);
                    }
                    else
                    {
                        barType.SetAutoCalcHookLengths(hStir135.Id, true);
                    }
                }
                catch
                {
                    // Ignore if hook type is not supported on this bar type
                }
            }
            else if (isD32 && hStd135 is not null)
            {
                try
                {
                    if (cfg.D32StandardHookLength_mm > 0)
                    {
                        barType.SetAutoCalcHookLengths(hStd135.Id, false);
                        barType.SetHookLength(hStd135.Id, cfg.D32StandardHookLength_mm * MmToFt);
                    }
                    else
                    {
                        barType.SetAutoCalcHookLengths(hStd135.Id, true);
                    }
                }
                catch
                {
                    // Ignore if hook type is not supported on this bar type
                }
            }

            result[mc.Mark] = barType;
        }

        return result;
    }

    private static RebarBarType? FindNearestBarType(List<RebarBarType> types, double targetMm)
    {
        RebarBarType? best = null;
        double bestDiff = double.PositiveInfinity;

        foreach (RebarBarType bt in types)
        {
            double diamMm = bt.BarNominalDiameter * FtToMm;
            double diff = Math.Abs(diamMm - targetMm);
            if (diff < bestDiff)
            {
                bestDiff = diff;
                best = bt;
            }
        }

        return best;
    }

    private static void SetDiameterSafe(RebarBarType bt, double diamFt)
    {
        try
        {
            if (Math.Abs(bt.BarNominalDiameter - diamFt) > 1e-6)
                bt.BarNominalDiameter = diamFt;
            if (Math.Abs(bt.BarModelDiameter - diamFt) > 1e-6)
                bt.BarModelDiameter = diamFt;
        }
        catch
        {
            // Ignore if read-only in family/template
        }
    }

    private static RebarHookType? FindHookType(Document doc, string hookName, RebarStyle expectedStyle)
    {
        var hooks = new FilteredElementCollector(doc)
            .OfClass(typeof(RebarHookType))
            .Cast<RebarHookType>()
            .Where(h => h.Style == expectedStyle)
            .ToList();

        if (hooks.Count == 0)
            return null;

        RebarHookType? exact = hooks.FirstOrDefault(h =>
            string.Equals(h.Name, hookName, StringComparison.OrdinalIgnoreCase));
        if (exact is not null)
            return exact;

        string normalizedTarget = hookName.Trim().TrimEnd('.');
        RebarHookType? normalized = hooks.FirstOrDefault(h =>
            string.Equals(h.Name.Trim().TrimEnd('.'), normalizedTarget, StringComparison.OrdinalIgnoreCase));
        if (normalized is not null)
            return normalized;

        if (expectedStyle == RebarStyle.StirrupTie)
        {
            RebarHookType? seismic135 = hooks.FirstOrDefault(h =>
                h.Name.Contains("135", StringComparison.OrdinalIgnoreCase) &&
                h.Name.Contains("Seismic", StringComparison.OrdinalIgnoreCase));
            if (seismic135 is not null)
                return seismic135;
        }

        return hooks.FirstOrDefault(h => h.Name.Contains("135", StringComparison.OrdinalIgnoreCase))
            ?? hooks.FirstOrDefault();
    }

    private static int DeleteExistingBuilderRebars(Document doc, ElementId hostId)
    {
        var toDelete = new List<ElementId>();
        var collector = new FilteredElementCollector(doc).OfClass(typeof(Rebar));

        foreach (Element el in collector)
        {
            if (el is not Rebar rb || rb.GetHostId() != hostId)
                continue;

            string? comment = rb.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS)?.AsString();
            if (!string.IsNullOrEmpty(comment) && comment.StartsWith(CommentPrefix, StringComparison.Ordinal))
            {
                toDelete.Add(rb.Id);
            }
        }

        if (toDelete.Count > 0)
            doc.Delete(toDelete);

        return toDelete.Count;
    }

    private static void Apply3DColorFilters(Document doc, View3D view3D, PierheadRebarConfig cfg)
    {
        ElementId solidFillId = new FilteredElementCollector(doc)
            .OfClass(typeof(FillPatternElement))
            .Cast<FillPatternElement>()
            .FirstOrDefault(fp => fp.GetFillPattern().IsSolidFill && fp.GetFillPattern().Target == FillPatternTarget.Drafting)
            ?.Id ?? ElementId.InvalidElementId;

        var existingFilters = new FilteredElementCollector(doc)
            .OfClass(typeof(ParameterFilterElement))
            .Cast<ParameterFilterElement>()
            .ToDictionary(f => f.Name, f => f, StringComparer.OrdinalIgnoreCase);

        var rebarCats = new List<ElementId> { new ElementId(BuiltInCategory.OST_Rebar) };
        var scheduleMarkParamId = new ElementId(BuiltInParameter.REBAR_ELEM_SCHEDULE_MARK);

        foreach (PierheadMarkConfig mc in cfg.MarkConfigs.Values)
        {
            if (!mc.Enabled)
                continue;

            string filterName = "Rebar_" + mc.Mark;
            var rule = ParameterFilterRuleFactory.CreateEqualsRule(scheduleMarkParamId, mc.Mark);
            var elemFilter = new ElementParameterFilter(rule);

            if (!existingFilters.TryGetValue(filterName, out ParameterFilterElement? filter))
            {
                filter = ParameterFilterElement.Create(doc, filterName, rebarCats, elemFilter);
                existingFilters[filterName] = filter;
            }
            else
            {
                filter.SetElementFilter(elemFilter);
            }

            var ogs = new OverrideGraphicSettings();
            var color = new Color(mc.ColorR, mc.ColorG, mc.ColorB);
            ogs.SetProjectionLineColor(color);
            ogs.SetSurfaceForegroundPatternColor(color);
            if (solidFillId != ElementId.InvalidElementId)
                ogs.SetSurfaceForegroundPatternId(solidFillId);

            view3D.SetFilterOverrides(filter.Id, ogs);
            view3D.SetFilterVisibility(filter.Id, true);
        }
    }

    private static void TryAutoFixCanHostRebar(
        Document doc,
        Element host,
        HashSet<long> fixedFamilyIds,
        List<string> warnings)
    {
        if (host is not FamilyInstance fi || host.Category?.BuiltInCategory != BuiltInCategory.OST_GenericModel)
            return;

        RebarHostData? hostData = RebarHostData.GetRebarHostData(host);
        if (hostData is not null && hostData.IsValidHost())
            return;

        Family? family = fi.Symbol?.Family;
        if (family is null || !family.IsEditable || !fixedFamilyIds.Add(family.Id.Value))
            return;

        try
        {
            Document famDoc = doc.EditFamily(family);
            using (var famTx = new Transaction(famDoc, "Enable CanHostRebar"))
            {
                famTx.Start();
                Parameter? matParam = famDoc.OwnerFamily?.get_Parameter(BuiltInParameter.FAMILY_STRUCT_MATERIAL_TYPE);
                if (matParam is not null && !matParam.IsReadOnly)
                    matParam.Set(1);

                Parameter? canHostParam = famDoc.OwnerFamily?.get_Parameter(BuiltInParameter.FAMILY_CAN_HOST_REBAR);
                if (canHostParam is not null && !canHostParam.IsReadOnly)
                    canHostParam.Set(1);

                famTx.Commit();
            }

            famDoc.LoadFamily(doc, new OverwriteFamilyLoadOptions());
            famDoc.Close(false);
        }
        catch (Exception ex)
        {
            warnings.Add($"AutoFix CanHostRebar gagal untuk family '{family.Name}': {ex.Message}");
        }
    }

    private static IList<Curve> BuildWorldCurves(PierheadGeometryInfo geom, PierheadBarCurve barCurve)
    {
        var curves = new List<Curve>(Math.Max(0, barCurve.Points.Count - 1));
        for (int i = 1; i < barCurve.Points.Count; i++)
        {
            XYZ p0 = ToWorldXyz(geom, barCurve.Points[i - 1]);
            XYZ p1 = ToWorldXyz(geom, barCurve.Points[i]);
            if (p0.DistanceTo(p1) > 1e-6)
                curves.Add(Line.CreateBound(p0, p1));
        }
        return curves;
    }

    private static XYZ ToWorldXyz(PierheadGeometryInfo geom, Point3Mm localPt)
    {
        Point3Mm wp = geom.LocalToWorld(localPt);
        return new XYZ(wp.X * MmToFt, wp.Y * MmToFt, wp.Z * MmToFt);
    }

    private static XYZ ToWorldUnitVector(PierheadGeometryInfo geom, Point3Mm localVec)
    {
        Point3Mm wv = geom.LocalToWorldVector(localVec);
        var xyz = new XYZ(wv.X, wv.Y, wv.Z);
        return xyz.IsZeroLength() ? XYZ.Zero : xyz.Normalize();
    }

    private static Point3Mm WorldToLocalMm(PierheadGeometryInfo geom, XYZ worldFt)
    {
        double dx = worldFt.X * FtToMm - geom.OriginX_mm;
        double dy = worldFt.Y * FtToMm - geom.OriginY_mm;
        double dz = worldFt.Z * FtToMm - geom.OriginZ_mm;

        return new Point3Mm(
            dx * geom.BasisXX + dy * geom.BasisXY + dz * geom.BasisXZ,
            dx * geom.BasisYX + dy * geom.BasisYY + dz * geom.BasisYZ,
            dx * geom.BasisZX + dy * geom.BasisZY + dz * geom.BasisZZ);
    }

    private sealed class OverwriteFamilyLoadOptions : IFamilyLoadOptions
    {
        public bool OnFamilyFound(bool familyInUse, out bool overwriteParameterValues)
        {
            overwriteParameterValues = true;
            return true;
        }

        public bool OnSharedFamilyFound(Family sharedFamily, bool familyInUse, out FamilySource source, out bool overwriteParameterValues)
        {
            source = FamilySource.Family;
            overwriteParameterValues = true;
            return true;
        }
    }
}
