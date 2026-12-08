using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Structure;
using BoredpileRebarBuilder.Core;
using BoredpileRebarBuilder.Models;

namespace BoredpileRebarBuilder.Revit;

/// <summary>
/// Creates, centers, tags, and verifies Revit 2025 / 2026 / 2027 rebar elements for bored piles.
/// </summary>
public sealed class RebarCreatorEngine
{
    private const double FtToMm = 304.8;
    private const double MmToFt = 1.0 / FtToMm;

    public List<BuildReport> BuildForPiles(Document doc, IReadOnlyList<PileGeometryInfo> piles, RebarConfig config)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(piles);
        ArgumentNullException.ThrowIfNull(config);

        var reports = new List<BuildReport>(piles.Count);
        var cache = new RebarLookupCache(doc);
        List<View3D> target3dViews = config.Naming.SetUnobscuredInActive3D
            ? CollectTarget3dViews(doc)
            : new List<View3D>();

        using var tg = new TransactionGroup(doc, "Boredpile Rebar Builder");
        tg.Start();

        foreach (PileGeometryInfo pile in piles)
        {
            BuildReport report = BuildSinglePile(doc, pile, config, cache, target3dViews);
            reports.Add(report);
        }

        tg.Assimilate();
        return reports;
    }

    private static BuildReport BuildSinglePile(
        Document doc,
        PileGeometryInfo pile,
        RebarConfig config,
        RebarLookupCache cache,
        List<View3D> target3dViews)
    {
        var report = new BuildReport
        {
            HostId = pile.HostId,
            HostName = pile.HostName
        };

        Element? host = doc.GetElement(new ElementId(pile.HostId));
        if (host is null)
        {
            report.Success = false;
            report.ErrorMessage = $"Elemen host dengan ID {pile.HostId} tidak ditemukan.";
            return report;
        }

        CagePlan plan = CageLayoutCalculator.Calculate(pile, config);
        report.Warnings.AddRange(plan.Warnings);

        RebarLookupCache.CollectPlanRequirements(plan, out var reqBarTypes, out var reqShapes, out var reqHooks);
        RebarStandardTransferService.EnsureRequiredStandards(
            doc, cache, reqBarTypes, reqShapes, reqHooks,
            config.AutoTransferMissingStandards, config.StandardTemplateRvtPath,
            out RebarTransferReport transferReport);
        report.Warnings.AddRange(transferReport.Warnings);

        List<string> validationErrors = cache.ValidatePlan(plan);
        if (validationErrors.Count > 0)
        {
            report.Success = false;
            report.ErrorMessage = string.Join(" | ", validationErrors);
            return report;
        }

        using var tx = new Transaction(doc, $"Boredpile Rebar - {pile.HostName}");
        try
        {
            tx.Start();

            string commentTag = config.Naming.CommentTagPrefix + pile.HostName;

            if (config.Naming.ReplaceExistingBuilderBars)
            {
                report.DeletedOldSets = DeleteExistingTaggedRebars(doc, host.Id, commentTag);
            }

            double cxFt = pile.CenterX_mm * MmToFt;
            double cyFt = pile.CenterY_mm * MmToFt;

            var createdRebars = new List<(Rebar Bar, string TypeName)>();
            var shapeBarsToCenter = new List<(Rebar Bar, double TargetZStartFt)>();
            var spiralBars = new List<Rebar>();

            // 1. Main longitudinal bars (M_00)
            foreach (MainBarPlan mb in plan.MainBars)
            {
                if (!cache.TryGetBarType(mb.BarTypeName, out RebarBarType? barType) ||
                    !cache.TryGetShape(mb.ShapeName, out RebarShape? shape))
                    continue;

                double rad = mb.Angle_deg * Math.PI / 180.0;
                var normal = new XYZ(-Math.Sin(rad), Math.Cos(rad), 0.0);
                var p0 = new XYZ(mb.X_mm * MmToFt, mb.Y_mm * MmToFt, mb.ZStart_mm * MmToFt);
                var p1 = new XYZ(mb.X_mm * MmToFt, mb.Y_mm * MmToFt, mb.ZEnd_mm * MmToFt);
                IList<Curve> curves = new List<Curve> { Line.CreateBound(p0, p1) };

#if REVIT2025
                Rebar rb = Rebar.CreateFromCurvesAndShape(
                    doc, shape, barType, null, null, host, normal, curves,
                    RebarHookOrientation.Left, RebarHookOrientation.Left);
#else
                var term = new BarTerminationsData(doc);
                Rebar rb = Rebar.CreateFromCurvesAndShape(doc, shape, barType, host, normal, curves, term);
#endif
                TagRebar(rb, commentTag, config.Naming, pile.HostName, mb.BarTypeName);
                createdRebars.Add((rb, mb.BarTypeName));
            }

            // 2. Spirals (MainSpiral & SpliceSpiral, M_SP)
            foreach (SpiralPlan sp in plan.Spirals)
            {
                if (!cache.TryGetBarType(sp.BarTypeName, out RebarBarType? barType) ||
                    !cache.TryGetShape(sp.ShapeName, out RebarShape? shape))
                    continue;

                double z0Ft = sp.ZStart_mm * MmToFt;
                var origin = new XYZ(cxFt, cyFt, z0Ft);
                Rebar rb = Rebar.CreateFromRebarShape(doc, shape, barType, host, origin, XYZ.BasisX, XYZ.BasisY);

                RebarShapeDrivenAccessor spAcc = rb.GetShapeDrivenAccessor();
                spAcc.Height = sp.Height_mm * MmToFt;
                spAcc.Pitch = sp.Pitch_mm * MmToFt;
                spAcc.BaseFinishingTurns = sp.BaseFinishingTurns;
                spAcc.TopFinishingTurns = sp.TopFinishingTurns;
                Parameter? pR = rb.LookupParameter("R");
                if (pR is not null && !pR.IsReadOnly)
                    pR.Set(sp.OuterRadius_mm * MmToFt);

                TagRebar(rb, commentTag, config.Naming, pile.HostName, sp.BarTypeName);
                createdRebars.Add((rb, sp.BarTypeName));
                shapeBarsToCenter.Add((rb, z0Ft));
                spiralBars.Add(rb);
            }

            // 3. Stiffener Rings (Main B3 + optional PDA Head B3, M_T3)
            void CreateStiffenerRing(StiffenerRingPlan sr)
            {
                if (!cache.TryGetBarType(sr.BarTypeName, out RebarBarType? barType) ||
                    !cache.TryGetShape(sr.ShapeName, out RebarShape? shape))
                    return;

                double z0Ft = sr.ZStart_mm * MmToFt;
                var origin = new XYZ(cxFt, cyFt, z0Ft);
                Rebar rb = Rebar.CreateFromRebarShape(doc, shape, barType, host, origin, XYZ.BasisX, XYZ.BasisY);

                rb.LookupParameter("R")?.Set(sr.OuterRadius_mm * MmToFt);
                rb.LookupParameter("A")?.Set(sr.OverlapArcLengthA_mm * MmToFt);

                RebarShapeDrivenAccessor acc = rb.GetShapeDrivenAccessor();
                if (sr.UseNumberWithSpacing)
                {
                    acc.SetLayoutAsNumberWithSpacing(
                        Math.Max(1, sr.EstimatedQuantity),
                        sr.Spacing_mm * MmToFt,
                        true,
                        true,
                        true);
                }
                else
                {
                    acc.SetLayoutAsMinimumClearSpacing(
                        sr.Spacing_mm * MmToFt,
                        sr.DistributionLength_mm * MmToFt,
                        true,
                        true,
                        true);
                }

                TagRebar(rb, commentTag, config.Naming, pile.HostName, sr.BarTypeName);
                createdRebars.Add((rb, sr.BarTypeName));
                shapeBarsToCenter.Add((rb, z0Ft));
            }

            if (plan.StiffenerRing is not null)
                CreateStiffenerRing(plan.StiffenerRing);

            if (plan.PdaHeadStiffenerRing is not null)
                CreateStiffenerRing(plan.PdaHeadStiffenerRing);

            // 4. Top Dowels (B5, M_T10 with 180° end hook)
            foreach (TopDowelPlan td in plan.TopDowels)
            {
                if (!cache.TryGetBarType(td.BarTypeName, out RebarBarType? barType) ||
                    !cache.TryGetShape(td.ShapeName, out RebarShape? shape))
                    continue;

                double rad = td.Angle_deg * Math.PI / 180.0;
                var normal = new XYZ(-Math.Sin(rad), Math.Cos(rad), 0.0);
                var p0 = new XYZ(td.X_mm * MmToFt, td.Y_mm * MmToFt, td.ZStart_mm * MmToFt);
                var p1 = new XYZ(td.X_mm * MmToFt, td.Y_mm * MmToFt, td.ZEnd_mm * MmToFt);
                IList<Curve> curves = new List<Curve> { Line.CreateBound(p0, p1) };

#if REVIT2025
                RebarHookType? endHook2025 = null;
                RebarHookOrientation endHookOrient2025 = RebarHookOrientation.Left;
                if (!string.IsNullOrWhiteSpace(td.EndHookTypeName) &&
                    cache.TryGetHook(td.EndHookTypeName, out RebarHookType? hookType2025))
                {
                    endHook2025 = hookType2025;
                    endHookOrient2025 = td.HookPointsInward
                        ? RebarHookOrientation.Right
                        : RebarHookOrientation.Left;
                }

                Rebar rb = Rebar.CreateFromCurvesAndShape(
                    doc, shape, barType, null, endHook2025, host, normal, curves,
                    RebarHookOrientation.Left, endHookOrient2025);
#else
                var term = new BarTerminationsData(doc);
                if (!string.IsNullOrWhiteSpace(td.EndHookTypeName) &&
                    cache.TryGetHook(td.EndHookTypeName, out RebarHookType? hookType))
                {
                    term.HookTypeIdAtEnd = hookType.Id;
                    term.TerminationOrientationAtEnd = td.HookPointsInward
                        ? RebarTerminationOrientation.Right
                        : RebarTerminationOrientation.Left;
                }

                Rebar rb = Rebar.CreateFromCurvesAndShape(doc, shape, barType, host, normal, curves, term);
#endif
                TagRebar(rb, commentTag, config.Naming, pile.HostName, td.BarTypeName);
                createdRebars.Add((rb, td.BarTypeName));
            }

            // 4b. PDA Test 2-Way Top Impact Head Mesh (B6, M_02 with 90° hooks down)
            foreach (HeadMeshBarPlan mb in plan.HeadMeshBars)
            {
                if (!cache.TryGetBarType(mb.BarTypeName, out RebarBarType? barType) ||
                    !cache.TryGetShape(mb.ShapeName, out RebarShape? shape))
                    continue;

                var p0 = new XYZ(mb.StartX_mm * MmToFt, mb.StartY_mm * MmToFt, mb.Z_mm * MmToFt);
                var p1 = new XYZ(mb.EndX_mm * MmToFt, mb.EndY_mm * MmToFt, mb.Z_mm * MmToFt);
                var normal = new XYZ(mb.NormalX, mb.NormalY, 0.0);
                IList<Curve> curves = new List<Curve> { Line.CreateBound(p0, p1) };

#if REVIT2025
                RebarHookType? meshHook2025 = null;
                if (!string.IsNullOrWhiteSpace(mb.HookTypeName) &&
                    cache.TryGetHook(mb.HookTypeName, out RebarHookType? hookType2025))
                {
                    meshHook2025 = hookType2025;
                }

                Rebar rb = Rebar.CreateFromCurvesAndShape(
                    doc, shape, barType, meshHook2025, meshHook2025, host, normal, curves,
                    RebarHookOrientation.Right, RebarHookOrientation.Right);
#else
                var term = new BarTerminationsData(doc);
                if (!string.IsNullOrWhiteSpace(mb.HookTypeName) &&
                    cache.TryGetHook(mb.HookTypeName, out RebarHookType? hookType))
                {
                    term.HookTypeIdAtStart = hookType.Id;
                    term.HookTypeIdAtEnd = hookType.Id;
                    term.TerminationOrientationAtStart = RebarTerminationOrientation.Right;
                    term.TerminationOrientationAtEnd = RebarTerminationOrientation.Right;
                }

                Rebar rb = Rebar.CreateFromCurvesAndShape(doc, shape, barType, host, normal, curves, term);
#endif
                TagRebar(rb, commentTag, config.Naming, pile.HostName, mb.BarTypeName);
                createdRebars.Add((rb, mb.BarTypeName));
            }

            // 5. Regenerate and center shape-driven spirals & stiffener rings to exact pile center
            doc.Regenerate();

            foreach (var (rb, targetZStartFt) in shapeBarsToCenter)
            {
                BoundingBoxXYZ? bb = rb.get_BoundingBox(null);
                IList<Curve> cl = rb.GetCenterlineCurves(
                    false,
                    false,
                    false,
                    MultiplanarOption.IncludeAllMultiplanarCurves,
                    0);

                if (bb is null || cl.Count == 0)
                    continue;

                double curCx = (bb.Min.X + bb.Max.X) * 0.5;
                double curCy = (bb.Min.Y + bb.Max.Y) * 0.5;
                double curZ0 = cl[0].GetEndPoint(0).Z;
                var delta = new XYZ(cxFt - curCx, cyFt - curCy, targetZStartFt - curZ0);

                if (delta.GetLength() > 1e-6)
                {
                    ElementTransformUtils.MoveElement(doc, rb.Id, delta);
                }
            }

            // 6. Set unobscured in active 3D / {3D} & apply per-type 3D color filters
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

            // 7. Post-commit read-back verification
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

            double maxErrMm = 0.0;
            foreach (Rebar sp in spiralBars)
            {
                BoundingBoxXYZ? bb = sp.get_BoundingBox(null);
                if (bb is null)
                    continue;

                double curCxMm = ((bb.Min.X + bb.Max.X) * 0.5) * FtToMm;
                double curCyMm = ((bb.Min.Y + bb.Max.Y) * 0.5) * FtToMm;
                double dx = curCxMm - pile.CenterX_mm;
                double dy = curCyMm - pile.CenterY_mm;
                double errMm = Math.Sqrt((dx * dx) + (dy * dy));
                if (errMm > maxErrMm)
                    maxErrMm = errMm;
            }
            report.MaxSpiralCenterErrorXY_mm = maxErrMm;

            if (plan.TopDowels.Count > 0)
            {
                report.MinDowelToMainDist_mm = plan.TopDowels.Min(d => d.DistanceToNearestMainBar_mm);
                report.MaxDowelToMainDist_mm = plan.TopDowels.Max(d => d.DistanceToNearestMainBar_mm);
            }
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

    private static void TagRebar(Rebar rb, string commentTag, NamingVisibilityConfig naming, string hostName, string barMark)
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
