using BoredpileRebarBuilder.BridgeTools.Models;

namespace BoredpileRebarBuilder.Tests;

/// <summary>
/// Tests for the five structure-view presets (Bored Pile, Pile Cap, Kolom, Pierhead, Pedestal LRB)
/// and the preset resolver. Every case is pure (no Revit API) so it runs inside the
/// zero-NuGet console test runner.
/// </summary>
internal static class StructureViewRecipeTests
{
    private sealed record RecipeCase(
        StructureViewPreset Preset,
        StructureViewKind[] Views,
        string Prefix,
        string SheetName,
        LongitudinalAxisStrategy? AxisStrategy);

    private static readonly RecipeCase[] Cases =
    [
        new(
            StructureViewPreset.BoredPile,
            [StructureViewKind.SideElevation, StructureViewKind.SpliceSections, StructureViewKind.ThreeD],
            "BP-01",
            "Detail Tulangan Bored Pile BP-01",
            null),
        new(
            StructureViewPreset.PileCap,
            [
                StructureViewKind.PlanTop,
                StructureViewKind.LongitudinalSection,
                StructureViewKind.TransverseSection,
                StructureViewKind.ThreeD
            ],
            "PC-01",
            "Detail Tulangan Pile Cap PC-01",
            LongitudinalAxisStrategy.LongerSide),
        new(
            StructureViewPreset.Kolom,
            [StructureViewKind.FrontElevation, StructureViewKind.SpliceSections, StructureViewKind.ThreeD],
            "K-01",
            "Detail Tulangan Kolom K-01",
            null),
        new(
            StructureViewPreset.Pierhead,
            [
                StructureViewKind.PlanTop,
                StructureViewKind.FrontElevation,
                StructureViewKind.LongitudinalSection,
                StructureViewKind.TransverseSection,
                StructureViewKind.ThreeD
            ],
            "PH-01",
            "Detail Tulangan Pierhead PH-01",
            LongitudinalAxisStrategy.InstanceBasisX),
        new(
            StructureViewPreset.PedestalLrb,
            [
                StructureViewKind.PlanTop,
                StructureViewKind.LongitudinalSection,
                StructureViewKind.TransverseSection,
                StructureViewKind.ThreeD
            ],
            "PD-01",
            "Detail Tulangan Pedestal LRB PD-01",
            LongitudinalAxisStrategy.InstanceBasisX)
    ];

    public static void RunAll(Action<string, Action> runTest)
    {
        runTest("60. StructureViewRecipe ForPreset returns the expected five recipe definitions",
            StructureViewRecipe_ForPreset_ReturnsExpectedRecipe);
        runTest("61. StructureViewRecipe BuildSheetName uses the supplied prefix",
            StructureViewRecipe_BuildSheetName_UsesSuppliedPrefix);
        runTest("62. StructureViewRecipe default prefixes are unique per preset",
            StructureViewRecipe_ForPreset_AllPresets_HaveUniqueDefaultPrefix);
        runTest("63. StructureViewRecipe ApplyViewDefaults enables exactly the recipe views",
            StructureViewRecipe_ApplyViewDefaults_EnablesExactlyRecipeViews);
        runTest("64. StructureViewRecipe ApplyDefaults fills preset naming and flags",
            StructureViewRecipe_ApplyDefaults_FillsPresetNamingAndFlags);
        runTest("65. StructureViewRecipe ApplyViewDefaults never shares a flag between presets",
            StructureViewRecipe_ApplyViewDefaults_NoFlagIsSharedBetweenPresets);
        runTest("66. StructureViewRecipe SetEnabled round-trips every view flag",
            StructureViewRecipe_SetEnabled_RoundTripsEveryFlag);
        runTest("67. StructureViewPresetResolver resolves Pedestal LRB / bearing names",
            StructureViewPresetResolver_Resolve_LrbPedestalBearing_ReturnsPedestalLrb);
        runTest("68. StructureViewPresetResolver resolves Pierhead variants",
            StructureViewPresetResolver_Resolve_PierheadVariants_ReturnsPierhead);
        runTest("69. StructureViewPresetResolver keeps Pier Cap as Pierhead, never Pile Cap",
            StructureViewPresetResolver_Resolve_PierheadWithCapKeyword_IsNotMistakenForPileCap);
        runTest("70. StructureViewPresetResolver resolves pile wording as Bored Pile",
            StructureViewPresetResolver_Resolve_PileWording_ReturnsBoredPile);
        runTest("71. StructureViewPresetResolver keeps Bearing Pile out of Pedestal LRB",
            StructureViewPresetResolver_Resolve_BearingPile_IsNotPedestalLrb);
        runTest("72. StructureViewPresetResolver keeps Pile Head out of Pierhead",
            StructureViewPresetResolver_Resolve_PileHead_IsNotPierhead);
        runTest("73. StructureViewPresetResolver lets Pedestal LRB win over pile wording",
            StructureViewPresetResolver_Resolve_PedestalLrb_WinsOverPileWording);
        runTest("74. StructureViewPresetResolver resolves Kolom variants",
            StructureViewPresetResolver_Resolve_KolomVariants_ReturnsKolom);
        runTest("75. StructureViewPresetResolver resolves Pile Cap variants",
            StructureViewPresetResolver_Resolve_PileCapVariants_ReturnsPileCap);
        runTest("76. StructureViewPresetResolver falls back to Kolom for column categories",
            StructureViewPresetResolver_Resolve_ColumnCategoryFallback_ReturnsKolom);
        runTest("77. StructureViewPresetResolver falls back to Bored Pile for unknown / empty metadata",
            StructureViewPresetResolver_Resolve_UnknownAndEmptyMetadata_FallBackToBoredPile);
        runTest("78. StructureViewPresetResolver Mark keyword wins over a generic family name",
            StructureViewPresetResolver_Resolve_MarkKeyword_WinsOverGenericFamily);
    }

    // ---------------------------------------------------------------- ForPreset

    private static void StructureViewRecipe_ForPreset_ReturnsExpectedRecipe()
    {
        foreach (RecipeCase expected in Cases)
        {
            StructureViewRecipe recipe = StructureViewRecipe.ForPreset(expected.Preset);

            AssertEqual(expected.Preset, recipe.Preset, $"{expected.Preset} Preset");
            AssertSequenceEqual(expected.Views, recipe.Views, $"{expected.Preset} Views");
            AssertEqual(expected.Prefix, recipe.DefaultPrefix, $"{expected.Preset} DefaultPrefix");
            AssertEqual(expected.SheetName, recipe.BuildSheetName(expected.Prefix),
                $"{expected.Preset} SheetName");
            AssertEqual(expected.AxisStrategy, recipe.AxisStrategy, $"{expected.Preset} AxisStrategy");
        }
    }

    private static void StructureViewRecipe_BuildSheetName_UsesSuppliedPrefix()
    {
        AssertEqual("Detail Tulangan Kolom K-07", StructureViewRecipe.Kolom.BuildSheetName("K-07"),
            "Kolom sheet name");
        AssertEqual("Detail Tulangan Pierhead PH-12", StructureViewRecipe.Pierhead.BuildSheetName("PH-12"),
            "Pierhead sheet name");
        AssertEqual("Detail Tulangan Pedestal LRB PD-03", StructureViewRecipe.PedestalLrb.BuildSheetName("PD-03"),
            "Pedestal LRB sheet name");
    }

    private static void StructureViewRecipe_ForPreset_AllPresets_HaveUniqueDefaultPrefix()
    {
        string[] prefixes = Enum.GetValues<StructureViewPreset>()
            .Select(preset => StructureViewRecipe.ForPreset(preset).DefaultPrefix)
            .ToArray();

        AssertEqual(prefixes.Length, prefixes.Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            "Distinct default prefix count");
    }

    // ---------------------------------------------------------------- flags

    private static void StructureViewRecipe_ApplyViewDefaults_EnablesExactlyRecipeViews()
    {
        foreach (RecipeCase expected in Cases)
        {
            ViewGenerationOptions options = new();
            StructureViewRecipe.ForPreset(expected.Preset).ApplyViewDefaults(options);

            foreach (StructureViewKind kind in Enum.GetValues<StructureViewKind>())
            {
                bool expectedEnabled = expected.Views.Contains(kind);
                AssertEqual(expectedEnabled, StructureViewRecipe.IsEnabled(options, kind),
                    $"{expected.Preset} {kind}");
            }
        }
    }

    private static void StructureViewRecipe_ApplyDefaults_FillsPresetNamingAndFlags()
    {
        ViewGenerationOptions options = new()
        {
            Preset = StructureViewPreset.BoredPile,
            ViewPrefix = "OLD",
            SheetNumber = "S-OLD",
            SheetName = "Old sheet"
        };

        StructureViewRecipe.ForPreset(StructureViewPreset.Pierhead).ApplyDefaults(options);

        AssertEqual(StructureViewPreset.Pierhead, options.Preset, "Preset");
        AssertEqual("PH-01", options.ViewPrefix, "ViewPrefix");
        AssertEqual("S-PH-01", options.SheetNumber, "SheetNumber");
        AssertEqual("Detail Tulangan Pierhead PH-01", options.SheetName, "SheetName");

        AssertTrue(options.IncludePlanTop, "Pierhead IncludePlanTop must be on");
        AssertTrue(options.IncludeFrontElevation, "Pierhead IncludeFrontElevation must be on");
        AssertTrue(options.IncludeLongitudinalSection, "Pierhead IncludeLongitudinalSection must be on");
        AssertTrue(options.IncludeTransverseSection, "Pierhead IncludeTransverseSection must be on");
        AssertTrue(options.IncludeThreeD, "Pierhead IncludeThreeD must be on");
        AssertTrue(!options.IncludeElevation, "Pierhead IncludeElevation must be off");
        AssertTrue(!options.IncludeSpliceSections, "Pierhead IncludeSpliceSections must be off");
    }

    private static void StructureViewRecipe_ApplyViewDefaults_NoFlagIsSharedBetweenPresets()
    {
        // A toggle that belongs to one preset must be switched off when another preset is applied.
        ViewGenerationOptions options = new();

        StructureViewRecipe.Kolom.ApplyViewDefaults(options);
        AssertTrue(options.IncludeFrontElevation, "Kolom IncludeFrontElevation must be on");
        AssertTrue(options.IncludeSpliceSections, "Kolom IncludeSpliceSections must be on");

        StructureViewRecipe.PedestalLrb.ApplyViewDefaults(options);
        AssertTrue(!options.IncludeFrontElevation, "Pedestal LRB IncludeFrontElevation must be off");
        AssertTrue(!options.IncludeSpliceSections, "Pedestal LRB IncludeSpliceSections must be off");
        AssertTrue(options.IncludePlanTop, "Pedestal LRB IncludePlanTop must be on");
        AssertTrue(options.IncludeLongitudinalSection, "Pedestal LRB IncludeLongitudinalSection must be on");
        AssertTrue(options.IncludeTransverseSection, "Pedestal LRB IncludeTransverseSection must be on");
        AssertTrue(options.IncludeThreeD, "Pedestal LRB IncludeThreeD must be on");
    }

    private static void StructureViewRecipe_SetEnabled_RoundTripsEveryFlag()
    {
        ViewGenerationOptions options = new()
        {
            IncludeElevation = true,
            IncludeFrontElevation = true,
            IncludePlanTop = true,
            IncludeLongitudinalSection = true,
            IncludeTransverseSection = true,
            IncludeSpliceSections = true,
            IncludeThreeD = true
        };

        foreach (StructureViewKind kind in Enum.GetValues<StructureViewKind>())
        {
            StructureViewRecipe.SetEnabled(options, kind, false);
            AssertTrue(!StructureViewRecipe.IsEnabled(options, kind), $"{kind} must be disabled");

            StructureViewRecipe.SetEnabled(options, kind, true);
            AssertTrue(StructureViewRecipe.IsEnabled(options, kind), $"{kind} must be enabled");
        }
    }

    // ---------------------------------------------------------------- resolver

    private static void StructureViewPresetResolver_Resolve_LrbPedestalBearing_ReturnsPedestalLrb()
    {
        string[] families = ["Bearing Pedestal LRB", "Pedestal LRB", "LRB 500x500", "Elastomeric Bearing"];

        foreach (string family in families)
        {
            AssertEqual(
                StructureViewPreset.PedestalLrb,
                StructureViewPresetResolver.Resolve("Structural Foundations", family, family, null, null),
                $"Resolve '{family}'");
        }
    }

    private static void StructureViewPresetResolver_Resolve_PierheadVariants_ReturnsPierhead()
    {
        string[] families = ["Pierhead", "Pier Head", "Piercap", "Pier Cap", "PIERHEAD P1"];

        foreach (string family in families)
        {
            StructureViewPreset preset =
                StructureViewPresetResolver.Resolve("Structural Foundations", family, family, null, null);

            AssertEqual(StructureViewPreset.Pierhead, preset, $"Resolve '{family}'");
            AssertTrue(preset != StructureViewPreset.PileCap, $"'{family}' must not be Pile Cap");
        }
    }

    private static void StructureViewPresetResolver_Resolve_PierheadWithCapKeyword_IsNotMistakenForPileCap()
    {
        // "Pier Cap" also contains "cap"; the specific Pierhead rule must win.
        AssertEqual(
            StructureViewPreset.Pierhead,
            StructureViewPresetResolver.Resolve(
                "Structural Foundations", "Pier Cap", "Pier Cap 1200x1800", "Pier Cap", null),
            "Pier Cap resolution");
    }

    private static void StructureViewPresetResolver_Resolve_PileWording_ReturnsBoredPile()
    {
        string[] families =
        [
            "Bored Pile",
            "Bored Pile BP 1000",
            "Bearing Pile",
            "Bearing Pile P1",
            "Pile Head",
            "Pile Head P2",
            "Drilled Pile"
        ];

        foreach (string family in families)
        {
            StructureViewPreset preset =
                StructureViewPresetResolver.Resolve("Structural Foundations", family, family, null, null);

            AssertEqual(StructureViewPreset.BoredPile, preset, $"Resolve '{family}'");
            AssertTrue(preset != StructureViewPreset.PedestalLrb, $"'{family}' must not be Pedestal LRB");
            AssertTrue(preset != StructureViewPreset.Pierhead, $"'{family}' must not be Pierhead");
        }
    }

    private static void StructureViewPresetResolver_Resolve_BearingPile_IsNotPedestalLrb()
    {
        // "Bearing Pile" contains "bearing", but it must never resolve to Pedestal LRB.
        AssertEqual(
            StructureViewPreset.BoredPile,
            StructureViewPresetResolver.Resolve(
                "Structural Foundations", "Bearing Pile", "Bearing Pile 600", "Bearing Pile", "BP-02"),
            "Bearing Pile resolution");
    }

    private static void StructureViewPresetResolver_Resolve_PileHead_IsNotPierhead()
    {
        // "Pile Head" contains "head", but it must never resolve to Pierhead.
        AssertEqual(
            StructureViewPreset.BoredPile,
            StructureViewPresetResolver.Resolve(
                "Structural Foundations", "Pile Head", "Pile Head 800", "Pile Head", "BP-03"),
            "Pile Head resolution");
    }

    private static void StructureViewPresetResolver_Resolve_PedestalLrb_WinsOverPileWording()
    {
        // An explicit Pedestal LRB / bearing name still wins even when "pile" also appears.
        AssertEqual(
            StructureViewPreset.PedestalLrb,
            StructureViewPresetResolver.Resolve(
                "Structural Foundations", "Pedestal LRB Bearing Pile", null, null, null),
            "Pedestal LRB over pile wording");
    }

    private static void StructureViewPresetResolver_Resolve_KolomVariants_ReturnsKolom()
    {
        string[] families = ["Kolom", "Column", "Pilar", "KOLOM UTAMA"];

        foreach (string family in families)
        {
            AssertEqual(
                StructureViewPreset.Kolom,
                StructureViewPresetResolver.Resolve(null, family, family, null, null),
                $"Resolve '{family}'");
        }
    }

    private static void StructureViewPresetResolver_Resolve_PileCapVariants_ReturnsPileCap()
    {
        string[] families = ["Pile Cap", "PileCap", "Poer", "Pile Cap P1"];

        foreach (string family in families)
        {
            AssertEqual(
                StructureViewPreset.PileCap,
                StructureViewPresetResolver.Resolve(null, family, family, null, null),
                $"Resolve '{family}'");
        }
    }

    private static void StructureViewPresetResolver_Resolve_ColumnCategoryFallback_ReturnsKolom()
    {
        string[] categories = ["Columns", "Structural Columns"];

        foreach (string category in categories)
        {
            AssertEqual(
                StructureViewPreset.Kolom,
                StructureViewPresetResolver.Resolve(category, null, null, null, null),
                $"Resolve category '{category}'");
        }
    }

    private static void StructureViewPresetResolver_Resolve_UnknownAndEmptyMetadata_FallBackToBoredPile()
    {
        AssertEqual(
            StructureViewPreset.BoredPile,
            StructureViewPresetResolver.Resolve(
                "Structural Foundations", "Bored Pile", "BP 1000", "Bored Pile", "BP-01"),
            "Unrecognised metadata fallback");

        AssertEqual(
            StructureViewPreset.BoredPile,
            StructureViewPresetResolver.Resolve(null, null, null, null, null),
            "Empty metadata fallback");
    }

    private static void StructureViewPresetResolver_Resolve_MarkKeyword_WinsOverGenericFamily()
    {
        // The element Mark can disambiguate a generically named family.
        AssertEqual(
            StructureViewPreset.PedestalLrb,
            StructureViewPresetResolver.Resolve(
                "Structural Foundations", "Concrete Foundation", "500x500", "Foundation", "PD-LRB-02"),
            "Mark keyword resolution");
    }

    // ---------------------------------------------------------------- assertions

    private static void AssertSequenceEqual<T>(IReadOnlyList<T> expected, IReadOnlyList<T> actual, string label)
    {
        if (expected.Count != actual.Count)
        {
            throw new Exception(
                $"{label}: expected {expected.Count} items [{string.Join(", ", expected)}], " +
                $"got {actual.Count} items [{string.Join(", ", actual)}].");
        }

        for (int i = 0; i < expected.Count; i++)
        {
            if (!EqualityComparer<T>.Default.Equals(expected[i], actual[i]))
            {
                throw new Exception($"{label}[{i}]: expected '{expected[i]}', got '{actual[i]}'.");
            }
        }
    }

    private static void AssertEqual<T>(T expected, T actual, string label)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new Exception($"{label}: expected '{expected}', got '{actual}'.");
        }
    }

    private static void AssertTrue(bool condition, string message)
    {
        if (!condition)
        {
            throw new Exception(message);
        }
    }
}
