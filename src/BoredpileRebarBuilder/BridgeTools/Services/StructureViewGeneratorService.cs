using System.Globalization;
using Autodesk.Revit.DB;
using BoredpileRebarBuilder.BridgeTools.Geometry;
using BoredpileRebarBuilder.BridgeTools.Models;

namespace BoredpileRebarBuilder.BridgeTools.Services;

/// <summary>
/// Generates structured Revit views (sections, elevations, horizontal cuts, and 3D isometric views)
/// tailored to bridge structural presets: Bored Pile, Pile Cap, Kolom, Pierhead and Pedestal LRB.
/// The per-preset plan (which views, naming, axis strategy) comes from <see cref="StructureViewRecipe"/>,
/// while this service only knows how to build each individual <see cref="StructureViewKind"/>.
/// </summary>
public sealed class StructureViewGeneratorService
{
    private const double FeetPerMm = 1.0 / 304.8;
    private const double MetersPerFoot = 0.3048;

    private readonly record struct ElementLocalFrame(
        XYZ Origin,
        XYZ AxisX,
        XYZ AxisY,
        XYZ AxisZ,
        double MinX,
        double MaxX,
        double MinY,
        double MaxY,
        double MinZ,
        double MaxZ,
        bool HasInstanceBasis)
    {
        public double SizeX => MaxX - MinX;
        public double SizeY => MaxY - MinY;
        public double SizeZ => MaxZ - MinZ;

        public XYZ ToWorld(double lx, double ly, double lz) =>
            Origin + (AxisX * lx) + (AxisY * ly) + (AxisZ * lz);
    }

    public List<View> GenerateViews(
        Document doc,
        Element hostElement,
        ViewGenerationOptions options,
        ViewGenerationResult result)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(hostElement);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(result);

        List<View> createdViews = [];

        ElementLocalFrame frame = ComputeElementFrame(hostElement);
        if (frame.SizeX <= 1e-4 && frame.SizeY <= 1e-4 && frame.SizeZ <= 1e-4)
        {
            result.Warnings.Add("Geometri elemen tidak dapat dibaca untuk membuat view.");
            return createdViews;
        }

        StructureViewRecipe recipe = StructureViewRecipe.ForPreset(options.Preset);
        ElementLocalFrame oriented = OrientFrame(frame, recipe.AxisStrategy);

        ElementId? sectionTypeId = FindViewFamilyTypeId(doc, ViewFamily.Section);
        ElementId? threeDTypeId = FindViewFamilyTypeId(doc, ViewFamily.ThreeDimensional);

        HashSet<string> usedViewNames = CollectExistingViewNames(doc);
        string prefix = string.IsNullOrWhiteSpace(options.ViewPrefix) ? "STR-01" : options.ViewPrefix.Trim();

        if (sectionTypeId is null && recipe.Views.Any(kind => kind != StructureViewKind.ThreeD))
        {
            result.Warnings.Add("Tipe view Section tidak ditemukan di proyek.");
        }

        ViewBuildContext context = new(
            doc,
            hostElement,
            oriented,
            options,
            recipe,
            sectionTypeId,
            threeDTypeId,
            prefix,
            usedViewNames,
            createdViews,
            result);

        foreach (StructureViewKind kind in recipe.Views)
        {
            if (!StructureViewRecipe.IsEnabled(options, kind))
            {
                continue;
            }

            switch (kind)
            {
                case StructureViewKind.SideElevation:
                    BuildSideElevation(context);
                    break;
                case StructureViewKind.FrontElevation:
                    BuildFrontElevation(context);
                    break;
                case StructureViewKind.PlanTop:
                    BuildPlanTop(context);
                    break;
                case StructureViewKind.LongitudinalSection:
                    BuildLongitudinalSection(context);
                    break;
                case StructureViewKind.TransverseSection:
                    BuildTransverseSection(context);
                    break;
                case StructureViewKind.SpliceSections:
                    BuildSpliceSections(context);
                    break;
                case StructureViewKind.ThreeD:
                    CreateIsometricView(context);
                    break;
            }
        }

        if (options.IsolateTargetElement && createdViews.Count > 0)
        {
            HashSet<long> keepIds = RebarSpliceDetectorService.CollectHostAndRebarIds(doc, hostElement);
            doc.Regenerate();

            foreach (View view in createdViews)
            {
                IsolateElementInView(doc, view, keepIds, result);
            }
        }

        return createdViews;
    }

    /// <summary>State shared by every per-view builder.</summary>
    private sealed class ViewBuildContext
    {
        public ViewBuildContext(
            Document doc,
            Element hostElement,
            ElementLocalFrame frame,
            ViewGenerationOptions options,
            StructureViewRecipe recipe,
            ElementId? sectionTypeId,
            ElementId? threeDTypeId,
            string prefix,
            HashSet<string> usedViewNames,
            List<View> createdViews,
            ViewGenerationResult result)
        {
            Doc = doc;
            HostElement = hostElement;
            Frame = frame;
            Options = options;
            Recipe = recipe;
            SectionTypeId = sectionTypeId;
            ThreeDTypeId = threeDTypeId;
            Prefix = prefix;
            UsedViewNames = usedViewNames;
            CreatedViews = createdViews;
            Result = result;

            (MarginXY, MarginZ) = ComputeMargins(recipe.Preset, frame);
            MinCoarserScale = Math.Max(100, Math.Max(options.ElevationScale, options.SectionScale));
        }

        public Document Doc { get; }
        public Element HostElement { get; }
        public ElementLocalFrame Frame { get; }
        public ViewGenerationOptions Options { get; }
        public StructureViewRecipe Recipe { get; }
        public ElementId? SectionTypeId { get; }
        public ElementId? ThreeDTypeId { get; }
        public string Prefix { get; }
        public HashSet<string> UsedViewNames { get; }
        public List<View> CreatedViews { get; }
        public ViewGenerationResult Result { get; }

        public double MarginXY { get; }
        public double MarginZ { get; }
        public int MinCoarserScale { get; }

        public double CenterX => (Frame.MinX + Frame.MaxX) * 0.5;
        public double CenterY => (Frame.MinY + Frame.MaxY) * 0.5;
        public double CenterZ => (Frame.MinZ + Frame.MaxZ) * 0.5;

        public bool HasSpliceSections => Recipe.HasView(StructureViewKind.SpliceSections);
    }

    // ---------------------------------------------------------------- builders

    /// <summary>Tampak Samping: full-height elevation looking along +AxisY (Bored Pile).</summary>
    private static void BuildSideElevation(ViewBuildContext context) =>
        BuildElevation(context, "Tampak Samping", "Tampak Samping");

    /// <summary>
    /// Tampak Depan: full-height elevation looking at the front face along +AxisY. The crop box is
    /// placed outside the front face (MinY - margin) so the whole front elevation is visible,
    /// unlike a longitudinal section which cuts through the element centre.
    /// </summary>
    private static void BuildFrontElevation(ViewBuildContext context) =>
        BuildElevation(context, "Tampak Depan", "Tampak Depan");

    private static void BuildElevation(ViewBuildContext context, string viewKind, string suffix)
    {
        if (context.SectionTypeId is null)
        {
            return;
        }

        ElementLocalFrame frame = context.Frame;
        double marginXY = context.MarginXY;

        // Keep the crop slightly wider than the splice cut line so the section head/tail
        // markers ("notasi section") of the horizontal splice sections fit inside the boundary.
        double widthFactor = context.HasSpliceSections ? 1.6 : 1.0;
        double halfW = (frame.SizeX * 0.5) + (marginXY * widthFactor);
        double halfH = (frame.SizeZ * 0.5) + context.MarginZ;
        double depth = frame.SizeY + (marginXY * 2.0);

        XYZ center = frame.ToWorld(
            context.CenterX,
            frame.MinY - marginXY,
            context.CenterZ);

        BoundingBoxXYZ sectionBox = BuildSectionBox(
            origin: center,
            right: frame.AxisX,
            up: frame.AxisZ,
            viewDir: frame.AxisY,
            minX: -halfW,
            maxX: halfW,
            minY: -halfH,
            maxY: halfH,
            minZ: 0.0,
            maxZ: depth);

        AddSectionView(
            context,
            sectionBox,
            $"{context.Prefix} - {suffix}",
            context.Options.ElevationScale,
            context.Options.ElevationTemplateIdValue,
            viewKind);
    }

    /// <summary>Tampak Atas: horizontal cut looking straight down (-AxisZ).</summary>
    private static void BuildPlanTop(ViewBuildContext context)
    {
        if (context.SectionTypeId is null)
        {
            return;
        }

        ElementLocalFrame frame = context.Frame;
        double marginXY = context.MarginXY;
        double marginZ = context.MarginZ;

        double halfX = (frame.SizeX * 0.5) + marginXY;
        double halfY = (frame.SizeY * 0.5) + marginXY;
        XYZ origin = frame.ToWorld(context.CenterX, context.CenterY, frame.MaxZ + marginZ);

        BoundingBoxXYZ sectionBox = BuildSectionBox(
            origin: origin,
            right: frame.AxisX,
            up: frame.AxisY,
            viewDir: -frame.AxisZ,
            minX: -halfX,
            maxX: halfX,
            minY: -halfY,
            maxY: halfY,
            minZ: 0.0,
            maxZ: frame.SizeZ + (marginZ * 2.0));

        AddSectionView(
            context,
            sectionBox,
            $"{context.Prefix} - Tampak Atas",
            context.Options.ElevationScale,
            context.Options.ElevationTemplateIdValue,
            "Tampak Atas");
    }

    /// <summary>Potongan Memanjang: cut through the centre along AxisX, looking along +AxisY.</summary>
    private static void BuildLongitudinalSection(ViewBuildContext context)
    {
        if (context.SectionTypeId is null)
        {
            return;
        }

        ElementLocalFrame frame = context.Frame;
        double marginXY = context.MarginXY;

        double halfW = (frame.SizeX * 0.5) + marginXY;
        double halfH = (frame.SizeZ * 0.5) + context.MarginZ;
        XYZ origin = frame.ToWorld(context.CenterX, context.CenterY, context.CenterZ);

        BoundingBoxXYZ sectionBox = BuildSectionBox(
            origin: origin,
            right: frame.AxisX,
            up: frame.AxisZ,
            viewDir: frame.AxisY,
            minX: -halfW,
            maxX: halfW,
            minY: -halfH,
            maxY: halfH,
            minZ: 0.0,
            maxZ: (frame.SizeY * 0.5) + marginXY);

        AddSectionView(
            context,
            sectionBox,
            $"{context.Prefix} - Pot. Memanjang",
            context.Options.SectionScale,
            context.Options.SectionTemplateIdValue,
            "Potongan Memanjang");
    }

    /// <summary>Potongan Melintang: cut through the centre along AxisY, looking along +AxisX.</summary>
    private static void BuildTransverseSection(ViewBuildContext context)
    {
        if (context.SectionTypeId is null)
        {
            return;
        }

        ElementLocalFrame frame = context.Frame;
        double marginXY = context.MarginXY;

        double halfW = (frame.SizeY * 0.5) + marginXY;
        double halfH = (frame.SizeZ * 0.5) + context.MarginZ;
        XYZ origin = frame.ToWorld(context.CenterX, context.CenterY, context.CenterZ);

        BoundingBoxXYZ sectionBox = BuildSectionBox(
            origin: origin,
            right: -frame.AxisY,
            up: frame.AxisZ,
            viewDir: frame.AxisX,
            minX: -halfW,
            maxX: halfW,
            minY: -halfH,
            maxY: halfH,
            minZ: 0.0,
            maxZ: (frame.SizeX * 0.5) + marginXY);

        AddSectionView(
            context,
            sectionBox,
            $"{context.Prefix} - Pot. Melintang",
            context.Options.SectionScale,
            context.Options.SectionTemplateIdValue,
            "Potongan Melintang");
    }

    /// <summary>
    /// Potongan Sambungan: one horizontal cut per detected longitudinal splice zone, with a single
    /// typical mid-height cut as fallback when no internal splice is found (Bored Pile / Kolom).
    /// The cut plane sits exactly at the detected splice elevation (origin.Z = spliceZ) and the
    /// view depth runs downwards (0..2*cutSliceHalfDepth), so coupler/butt joints (lap = 0) as well
    /// as lap splices are cut right in the connection zone and the elevation in the view name
    /// always matches the real cut plane.
    /// </summary>
    private static void BuildSpliceSections(ViewBuildContext context)
    {
        if (context.SectionTypeId is null)
        {
            return;
        }

        ElementLocalFrame frame = context.Frame;
        double marginXY = context.MarginXY;

        double worldMinZ = frame.Origin.Z + frame.MinZ;
        double worldMaxZ = frame.Origin.Z + frame.MaxZ;
        List<SpliceElevationClustering.SpliceZone> splices = RebarSpliceDetectorService.DetectVerticalHostSplices(
            context.Doc,
            context.HostElement,
            worldMinZ,
            worldMaxZ,
            context.Options.SpliceMergeToleranceMm);

        context.Result.DetectedSpliceZoneCount = splices.Count;

        double halfX = (frame.SizeX * 0.5) + marginXY;
        double halfY = (frame.SizeY * 0.5) + marginXY;
        double cutSliceHalfDepth = 250.0 * FeetPerMm;

        // Plan position of the host centre (local z = 0 is irrelevant on the horizontal plane).
        XYZ planCenter = frame.ToWorld(context.CenterX, context.CenterY, 0.0);

        if (splices.Count > 0)
        {
            for (int i = 0; i < splices.Count; i++)
            {
                double spliceZ = splices[i].ElevationFeet;
                double elevMeters = spliceZ * MetersPerFoot;
                string elevLabel = elevMeters.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture);

                BoundingBoxXYZ cutBox = BuildHorizontalCutBox(
                    frame,
                    planCenter,
                    spliceZ,
                    cutSliceHalfDepth,
                    halfX,
                    halfY);

                AddSectionView(
                    context,
                    cutBox,
                    $"{context.Prefix} - Pot. Sambungan {i + 1} (El. {elevLabel}m)",
                    context.Options.SectionScale,
                    context.Options.SectionTemplateIdValue,
                    "Potongan Sambungan",
                    elevMeters);
            }

            return;
        }

        // Fallback: create 1 typical mid-height horizontal section when no internal splice is detected.
        double midZ = (worldMinZ + worldMaxZ) * 0.5;

        BoundingBoxXYZ typicalBox = BuildHorizontalCutBox(
            frame,
            planCenter,
            midZ,
            cutSliceHalfDepth,
            halfX,
            halfY);

        AddSectionView(
            context,
            typicalBox,
            $"{context.Prefix} - Pot. Tipikal",
            context.Options.SectionScale,
            context.Options.SectionTemplateIdValue,
            "Potongan Tipikal",
            midZ * MetersPerFoot);

        string hostLabel = context.Recipe.Preset == StructureViewPreset.Kolom ? "kolom" : "bored pile";
        context.Result.Notes.Add(
            $"Tidak ditemukan sambungan besi internal pada {hostLabel}; dibuat 1 potongan tipikal di tengah elemen.");
    }

    /// <summary>
    /// Builds a horizontal cut box (looking straight down, viewDir = -AxisZ) whose cut plane is
    /// exactly at <paramref name="cutZ"/>. The visible depth runs from the cut plane downwards
    /// (local Z 0..2*halfDepth), matching the convention verified for the other section builders.
    /// </summary>
    private static BoundingBoxXYZ BuildHorizontalCutBox(
        ElementLocalFrame frame,
        XYZ planCenter,
        double cutZ,
        double halfDepth,
        double halfX,
        double halfY)
    {
        return BuildSectionBox(
            origin: new XYZ(planCenter.X, planCenter.Y, cutZ),
            right: frame.AxisX,
            up: frame.AxisY,
            viewDir: -frame.AxisZ,
            minX: -halfX,
            maxX: halfX,
            minY: -halfY,
            maxY: halfY,
            minZ: 0.0,
            maxZ: halfDepth * 2.0);
    }

    /// <summary>3D Isometrik with a tight section box around the element.</summary>
    private static void CreateIsometricView(ViewBuildContext context)
    {
        if (context.ThreeDTypeId is null)
        {
            context.Result.Warnings.Add("Tipe view 3D tidak ditemukan di proyek.");
            return;
        }

        ElementLocalFrame frame = context.Frame;
        double marginXY = context.MarginXY;
        double marginZ = context.MarginZ;

        View3D view3d = View3D.CreateIsometric(context.Doc, context.ThreeDTypeId);
        view3d.Name = MakeUniqueName($"{context.Prefix} - 3D Isometrik", context.UsedViewNames);
        view3d.Scale = Math.Max(1, context.Options.ThreeDScale);

        // Build tight world-aligned section box around the element's 8 local corners.
        XYZ[] corners =
        [
            frame.ToWorld(frame.MinX - marginXY, frame.MinY - marginXY, frame.MinZ - marginZ),
            frame.ToWorld(frame.MaxX + marginXY, frame.MinY - marginXY, frame.MinZ - marginZ),
            frame.ToWorld(frame.MinX - marginXY, frame.MaxY + marginXY, frame.MinZ - marginZ),
            frame.ToWorld(frame.MaxX + marginXY, frame.MaxY + marginXY, frame.MinZ - marginZ),
            frame.ToWorld(frame.MinX - marginXY, frame.MinY - marginXY, frame.MaxZ + marginZ),
            frame.ToWorld(frame.MaxX + marginXY, frame.MinY - marginXY, frame.MaxZ + marginZ),
            frame.ToWorld(frame.MinX - marginXY, frame.MaxY + marginXY, frame.MaxZ + marginZ),
            frame.ToWorld(frame.MaxX + marginXY, frame.MaxY + marginXY, frame.MaxZ + marginZ)
        ];

        double minX = corners.Min(c => c.X);
        double minY = corners.Min(c => c.Y);
        double minZ = corners.Min(c => c.Z);
        double maxX = corners.Max(c => c.X);
        double maxY = corners.Max(c => c.Y);
        double maxZ = corners.Max(c => c.Z);

        BoundingBoxXYZ sectionBox = new()
        {
            Min = new XYZ(minX, minY, minZ),
            Max = new XYZ(maxX, maxY, maxZ),
            Enabled = true
        };
        view3d.SetSectionBox(sectionBox);

        // Clean isometric direction derived from the element local frame, so the view reads
        // consistently for rotated/ skewed instances. Up is kept close to +Z (never upside down).
        XYZ center = new((minX + maxX) * 0.5, (minY + maxY) * 0.5, (minZ + maxZ) * 0.5);

        XYZ forward = (-frame.AxisX + frame.AxisY - (frame.AxisZ * 0.8)).Normalize();
        XYZ right = forward.CrossProduct(XYZ.BasisZ);
        if (right.GetLength() < 1e-6)
        {
            right = frame.AxisX;
        }

        right = right.Normalize();
        XYZ up = right.CrossProduct(forward).Normalize();

        if (up.Z < 0.1)
        {
            // Degenerate frame (e.g. skewed axis): fall back to the standard clean isometric.
            forward = new XYZ(-1.0, 1.0, -0.8).Normalize();
            right = forward.CrossProduct(XYZ.BasisZ).Normalize();
            up = right.CrossProduct(forward).Normalize();
        }

        double dist = Math.Max(maxX - minX, Math.Max(maxY - minY, maxZ - minZ)) * 2.5;
        XYZ eye = center - (forward * dist);

        view3d.SetOrientation(new ViewOrientation3D(eye, up, forward));

        if (context.Options.ThreeDTemplateIdValue > 0)
        {
            TryApplyTemplate(view3d, context.Options.ThreeDTemplateIdValue, context.Result);
        }

        context.CreatedViews.Add(view3d);
        context.Result.CreatedViews.Add(new GeneratedViewInfo(view3d.Id.Value, view3d.Name, "3D Isometrik"));
    }

    // ---------------------------------------------------------------- shared helpers

    private static View? AddSectionView(
        ViewBuildContext context,
        BoundingBoxXYZ sectionBox,
        string baseName,
        int scale,
        long templateIdValue,
        string viewKind,
        double? elevationMeters = null)
    {
        if (context.SectionTypeId is null)
        {
            return null;
        }

        ViewSection view = ViewSection.CreateSection(context.Doc, context.SectionTypeId, sectionBox);

        ConfigureSectionView(
            view,
            scale,
            templateIdValue,
            context.MinCoarserScale,
            MakeUniqueName(baseName, context.UsedViewNames),
            context.Result);

        EnsureSectionMarkersVisible(view);

        context.CreatedViews.Add(view);
        context.Result.CreatedViews.Add(new GeneratedViewInfo(view.Id.Value, view.Name, viewKind, elevationMeters));
        return view;
    }

    /// <summary>Chooses the crop margins per preset; small elements get proportionally small margins.</summary>
    private static (double MarginXY, double MarginZ) ComputeMargins(
        StructureViewPreset preset,
        ElementLocalFrame frame)
    {
        double minSide = Math.Min(frame.SizeX, frame.SizeY);
        double maxSide = Math.Max(frame.SizeX, frame.SizeY);

        return preset switch
        {
            StructureViewPreset.BoredPile => (
                Math.Max(300.0 * FeetPerMm, maxSide * 0.35),
                Math.Max(350.0 * FeetPerMm, frame.SizeZ * 0.05)),

            StructureViewPreset.Kolom => (
                Math.Max(250.0 * FeetPerMm, minSide * 0.20),
                Math.Max(300.0 * FeetPerMm, frame.SizeZ * 0.08)),

            StructureViewPreset.Pierhead => (
                Math.Max(400.0 * FeetPerMm, minSide * 0.20),
                Math.Max(400.0 * FeetPerMm, frame.SizeZ * 0.25)),

            StructureViewPreset.PedestalLrb => (
                Math.Max(150.0 * FeetPerMm, minSide * 0.20),
                Math.Max(200.0 * FeetPerMm, frame.SizeZ * 0.20)),

            // Pile Cap (legacy behaviour)
            _ => (
                Math.Max(400.0 * FeetPerMm, minSide * 0.20),
                Math.Max(400.0 * FeetPerMm, frame.SizeZ * 0.35))
        };
    }

    /// <summary>
    /// Applies the preset's longitudinal axis strategy. InstanceBasisX keeps the family's local X
    /// (assumed to be the Memanjang direction) and only falls back to the longer side when the
    /// instance basis is unavailable (non-family instance or degenerate basis at creation time).
    /// </summary>
    private static ElementLocalFrame OrientFrame(ElementLocalFrame frame, LongitudinalAxisStrategy? strategy)
    {
        // ComputeElementFrame always yields a unit-length AxisX (either the normalized instance
        // basis or XYZ.BasisX), so a length check here would be dead code.
        bool useLongerSide = strategy == LongitudinalAxisStrategy.LongerSide
            || (strategy == LongitudinalAxisStrategy.InstanceBasisX && !frame.HasInstanceBasis);

        if (!useLongerSide || frame.SizeY <= frame.SizeX)
        {
            return frame;
        }

        // Swap axes so AxisX becomes the longer horizontal axis (Memanjang) and AxisY the shorter one.
        return new ElementLocalFrame(
            frame.Origin,
            frame.AxisY,
            -frame.AxisX,
            frame.AxisZ,
            frame.MinY,
            frame.MaxY,
            -frame.MaxX,
            -frame.MinX,
            frame.MinZ,
            frame.MaxZ,
            frame.HasInstanceBasis);
    }

    private static void ConfigureSectionView(
        ViewSection view,
        int scale,
        long templateIdValue,
        int minCoarserScale,
        string name,
        ViewGenerationResult result)
    {
        view.Name = name;
        view.Scale = Math.Max(1, scale);
        view.CropBoxActive = true;
        view.CropBoxVisible = false;

        // Set before the template: a template may lock the parameter, but when it does not the
        // value must still be in place, so it is applied again afterwards.
        SetCoarserScaleThreshold(view, minCoarserScale);

        if (templateIdValue > 0)
        {
            TryApplyTemplate(view, templateIdValue, result);
            SetCoarserScaleThreshold(view, minCoarserScale);
        }
    }

    /// <summary>
    /// Raises "Hide at scales coarser than" so the section marker stays visible in coarser
    /// parent views (e.g. 1:50 elevations). Locked-by-template parameters are left untouched.
    /// </summary>
    private static void SetCoarserScaleThreshold(ViewSection view, int minCoarserScale)
    {
        try
        {
            Parameter? p = view.get_Parameter(BuiltInParameter.SECTION_COARSER_SCALE_PULLDOWN_METRIC);
            if (p is not null && !p.IsReadOnly)
            {
                p.Set(minCoarserScale);
            }
        }
        catch
        {
            // Parameter locked by view template or unsupported on this section type; ignore.
        }
    }

    /// <summary>
    /// Keeps section head/tail markers ("notasi section") visible by disabling the annotation crop
    /// and un-hiding OST_Sections in the created view.
    /// </summary>
    private static void EnsureSectionMarkersVisible(ViewSection parentView)
    {
        try
        {
            Parameter? annotationCrop = parentView.get_Parameter(BuiltInParameter.VIEWER_ANNOTATION_CROP_ACTIVE);
            if (annotationCrop is not null && !annotationCrop.IsReadOnly)
            {
                annotationCrop.Set(0);
            }
        }
        catch
        {
            // Annotation crop parameter unavailable; ignore.
        }

        try
        {
            ElementId sectionsCatId = new(BuiltInCategory.OST_Sections);
            if (parentView.CanCategoryBeHidden(sectionsCatId))
            {
                parentView.SetCategoryHidden(sectionsCatId, false);
            }
        }
        catch
        {
            // Category visibility cannot be changed in this view; ignore.
        }
    }

    /// <summary>
    /// Hides every model element in the view that is neither the host element nor one of its
    /// hosted rebar, while keeping annotation categories (Grids, Levels, Reference Planes,
    /// dimensions, tags) visible.
    /// </summary>
    private static void IsolateElementInView(
        Document doc,
        View view,
        HashSet<long> keepIds,
        ViewGenerationResult result)
    {
        try
        {
            List<ElementId> toHide = [];

            foreach (Element element in new FilteredElementCollector(doc, view.Id).WhereElementIsNotElementType())
            {
                if (keepIds.Contains(element.Id.Value))
                {
                    continue;
                }

                // CategoryType.Model keeps grids, levels, section markers, reference planes,
                // dimensions and tags (annotation categories) visible.
                if (element.Category is null || element.Category.CategoryType != CategoryType.Model)
                {
                    continue;
                }

                if (!element.CanBeHidden(view))
                {
                    continue;
                }

                toHide.Add(element.Id);
            }

            if (toHide.Count > 0)
            {
                view.HideElements(toHide);
            }
        }
        catch (Exception ex)
        {
            result.Warnings.Add($"Isolasi elemen pada view '{view.Name}' tidak sepenuhnya berhasil: {ex.Message}");
        }
    }

    private static void TryApplyTemplate(View view, long templateIdValue, ViewGenerationResult result)
    {
        try
        {
            view.ViewTemplateId = new ElementId(templateIdValue);
        }
        catch (Exception ex)
        {
            result.Warnings.Add($"Template view tidak dapat diterapkan ke '{view.Name}': {ex.Message}");
        }
    }

    private static BoundingBoxXYZ BuildSectionBox(
        XYZ origin,
        XYZ right,
        XYZ up,
        XYZ viewDir,
        double minX,
        double maxX,
        double minY,
        double maxY,
        double minZ,
        double maxZ)
    {
        Transform t = Transform.Identity;
        t.Origin = origin;
        t.BasisX = right.Normalize();
        t.BasisY = up.Normalize();
        t.BasisZ = viewDir.Normalize();

        return new BoundingBoxXYZ
        {
            Transform = t,
            Min = new XYZ(minX, minY, minZ),
            Max = new XYZ(maxX, maxY, maxZ)
        };
    }

    private static ElementLocalFrame ComputeElementFrame(Element element)
    {
        XYZ axisX = XYZ.BasisX;
        XYZ axisY = XYZ.BasisY;
        XYZ axisZ = XYZ.BasisZ;
        bool hasInstanceBasis = false;

        if (element is FamilyInstance fi)
        {
            Transform instTransform = fi.GetTransform();
            XYZ flatX = new(instTransform.BasisX.X, instTransform.BasisX.Y, 0.0);
            if (flatX.GetLength() > 1e-4)
            {
                axisX = flatX.Normalize();
                axisY = axisZ.CrossProduct(axisX).Normalize();
                hasInstanceBasis = true;
            }
        }

        BoundingBoxXYZ? bb = element.get_BoundingBox(null);
        XYZ origin = bb is not null
            ? new XYZ((bb.Min.X + bb.Max.X) * 0.5, (bb.Min.Y + bb.Max.Y) * 0.5, (bb.Min.Z + bb.Max.Z) * 0.5)
            : XYZ.Zero;

        // Collect solid vertices to get a tight local bounding box (critical for skewed pile caps).
        List<XYZ> points = CollectGeometryPoints(element);
        if (points.Count == 0 && bb is not null)
        {
            points.Add(bb.Min);
            points.Add(bb.Max);
            points.Add(new XYZ(bb.Min.X, bb.Max.Y, bb.Min.Z));
            points.Add(new XYZ(bb.Max.X, bb.Min.Y, bb.Max.Z));
        }

        if (points.Count == 0)
        {
            return new ElementLocalFrame(origin, axisX, axisY, axisZ, 0, 0, 0, 0, 0, 0, hasInstanceBasis);
        }

        double minX = double.MaxValue, maxX = double.MinValue;
        double minY = double.MaxValue, maxY = double.MinValue;
        double minZ = double.MaxValue, maxZ = double.MinValue;

        foreach (XYZ pt in points)
        {
            XYZ d = pt - origin;
            double lx = d.DotProduct(axisX);
            double ly = d.DotProduct(axisY);
            double lz = d.DotProduct(axisZ);

            if (lx < minX) minX = lx;
            if (lx > maxX) maxX = lx;
            if (ly < minY) minY = ly;
            if (ly > maxY) maxY = ly;
            if (lz < minZ) minZ = lz;
            if (lz > maxZ) maxZ = lz;
        }

        return new ElementLocalFrame(origin, axisX, axisY, axisZ, minX, maxX, minY, maxY, minZ, maxZ, hasInstanceBasis);
    }

    private static List<XYZ> CollectGeometryPoints(Element element)
    {
        List<XYZ> points = [];
        try
        {
            Options geomOptions = new() { ComputeReferences = false, DetailLevel = ViewDetailLevel.Coarse };
            GeometryElement? geom = element.get_Geometry(geomOptions);
            if (geom is null)
            {
                return points;
            }

            AppendGeometryPoints(geom, Transform.Identity, points);
        }
        catch
        {
            // Fallback to element BoundingBoxXYZ in caller.
        }

        return points;
    }

    private static void AppendGeometryPoints(GeometryElement geom, Transform transform, List<XYZ> points)
    {
        foreach (GeometryObject obj in geom)
        {
            if (obj is Solid solid && solid.Volume > 1e-6)
            {
                foreach (Edge edge in solid.Edges)
                {
                    foreach (XYZ pt in edge.Tessellate())
                    {
                        points.Add(transform.OfPoint(pt));
                    }
                }
            }
            else if (obj is GeometryInstance inst)
            {
                GeometryElement? instGeom = inst.GetSymbolGeometry();
                if (instGeom is not null)
                {
                    AppendGeometryPoints(instGeom, transform.Multiply(inst.Transform), points);
                }
            }
        }
    }

    private static ElementId? FindViewFamilyTypeId(Document doc, ViewFamily family)
    {
        return new FilteredElementCollector(doc)
            .OfClass(typeof(ViewFamilyType))
            .Cast<ViewFamilyType>()
            .FirstOrDefault(vft => vft.ViewFamily == family)
            ?.Id;
    }

    private static HashSet<string> CollectExistingViewNames(Document doc)
    {
        return new FilteredElementCollector(doc)
            .OfClass(typeof(View))
            .Cast<View>()
            .Select(v => v.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static string MakeUniqueName(string baseName, HashSet<string> usedNames)
    {
        // Strip characters forbidden in Revit view names.
        string clean = baseName
            .Replace('{', '(').Replace('}', ')')
            .Replace('[', '(').Replace(']', ')')
            .Replace('|', '-').Replace(';', '-')
            .Replace('<', '(').Replace('>', ')')
            .Replace('?', '-').Replace('`', '\'')
            .Replace('~', '-');

        if (usedNames.Add(clean))
        {
            return clean;
        }

        for (int i = 2; i < 1000; i++)
        {
            string candidate = $"{clean} ({i})";
            if (usedNames.Add(candidate))
            {
                return candidate;
            }
        }

        return $"{clean}_{Guid.NewGuid():N}"[..Math.Min(clean.Length + 9, 64)];
    }
}
