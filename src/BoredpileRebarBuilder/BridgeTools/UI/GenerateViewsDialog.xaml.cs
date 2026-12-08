using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BoredpileRebarBuilder.BridgeTools.Models;

namespace BoredpileRebarBuilder.BridgeTools.UI;

/// <summary>Dialog to create structural views and (optionally) an auto-laid-out sheet.</summary>
public partial class GenerateViewsDialog : Window
{
    private const double SpliceToleranceMinMm = 50.0;
    private const double SpliceToleranceMaxMm = 2000.0;
    private const double SpliceToleranceDefaultMm = 300.0;

    private const int CustomScaleValue = -1;
    private const int MinCustomScale = 1;
    private const int MaxCustomScale = 5000;

    private static readonly int[] StandardScales = [10, 20, 25, 50, 75, 100];

    private readonly ViewGenerationOptions _options;

    private TextBox? _firstInvalidField;

    /// <summary>Preset that produced the currently shown prefix / sheet naming values.</summary>
    private StructureViewPreset _lastPreset;

    /// <summary>False while the dialog is still being populated, so preset changes cannot fire early.</summary>
    private bool _namingReady;

    public GenerateViewsDialog(
        ViewGenerationOptions options,
        string selectedElementSummary,
        IReadOnlyList<ComboItem> elevationTemplates,
        IReadOnlyList<ComboItem> sectionTemplates,
        IReadOnlyList<ComboItem> threeDTemplates,
        IReadOnlyList<ComboItem> titleBlocks)
    {
        InitializeComponent();

        _options = options ?? throw new ArgumentNullException(nameof(options));

        SubtitleText.Text = string.IsNullOrWhiteSpace(selectedElementSummary)
            ? "Elemen: belum ada elemen dipilih"
            : selectedElementSummary.Trim();

        PopulatePresets();
        PopulateScaleCombo(ElevationScaleCombo, ElevationCustomScaleBox, _options.ElevationScale, 50);
        PopulateScaleCombo(SectionScaleCombo, SectionCustomScaleBox, _options.SectionScale, 20);
        PopulateScaleCombo(ThreeDScaleCombo, ThreeDCustomScaleBox, _options.ThreeDScale, 50);
        PopulateTemplates(ElevationTemplateCombo, elevationTemplates, _options.ElevationTemplateIdValue);
        PopulateTemplates(SectionTemplateCombo, sectionTemplates, _options.SectionTemplateIdValue);
        PopulateTemplates(ThreeDTemplateCombo, threeDTemplates, _options.ThreeDTemplateIdValue);
        PopulateTemplates(TitleBlockCombo, titleBlocks, _options.TitleBlockTypeIdValue);
        PopulateValues();

        UpdatePresetPanels();
        UpdateSpliceToleranceState();
        UpdateSheetOptionsPanel();
    }

    private void PopulatePresets()
    {
        List<ComboItem> items =
        [
            new(StructureViewPreset.BoredPile, "Bored Pile (Tampak Samping, Pot. Sambungan, 3D)"),
            new(StructureViewPreset.PileCap, "Pile Cap (Tampak Atas, Pot. Memanjang & Melintang, 3D)"),
            new(StructureViewPreset.Kolom, "Kolom (Tampak Depan, Pot. Sambungan, 3D)"),
            new(StructureViewPreset.Pierhead, "Pierhead (Tampak Atas, Tampak Depan, Pot. Melintang & Memanjang, 3D)"),
            new(StructureViewPreset.PedestalLrb, "Pedestal LRB (Tampak Atas, Pot. Melintang & Memanjang, 3D)")
        ];

        PresetCombo.ItemsSource = items;
        PresetCombo.SelectedItem =
            items.FirstOrDefault(item => item.Value is StructureViewPreset preset && preset == _options.Preset)
            ?? items[0];
    }

    private void PopulateScaleCombo(ComboBox combo, TextBox customBox, int currentScale, int fallbackScale)
    {
        List<ComboItem> items = [];
        foreach (int scale in StandardScales)
        {
            items.Add(new ComboItem(scale, $"1 : {scale}"));
        }

        items.Add(new ComboItem(CustomScaleValue, "Kustom..."));

        combo.ItemsSource = items;

        int effectiveScale = currentScale is >= MinCustomScale and <= MaxCustomScale
            ? currentScale
            : fallbackScale;

        ComboItem? standard = items.FirstOrDefault(item => item.Value is int scale && scale == effectiveScale);

        if (standard is not null)
        {
            combo.SelectedItem = standard;
            customBox.Visibility = Visibility.Collapsed;
            return;
        }

        combo.SelectedItem = items[^1];
        customBox.Text = effectiveScale.ToString(CultureInfo.CurrentCulture);
        customBox.Visibility = Visibility.Visible;
    }

    private void Scale_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (ElevationCustomScaleBox is null || SectionCustomScaleBox is null || ThreeDCustomScaleBox is null)
        {
            return;
        }

        SyncCustomScaleVisibility(ElevationScaleCombo, ElevationCustomScaleBox, _options?.ElevationScale ?? 50);
        SyncCustomScaleVisibility(SectionScaleCombo, SectionCustomScaleBox, _options?.SectionScale ?? 20);
        SyncCustomScaleVisibility(ThreeDScaleCombo, ThreeDCustomScaleBox, _options?.ThreeDScale ?? 50);
    }

    private static void SyncCustomScaleVisibility(ComboBox? combo, TextBox box, int currentScale)
    {
        bool isCustom = combo?.SelectedItem is ComboItem { Value: int value } && value == CustomScaleValue;

        box.Visibility = isCustom ? Visibility.Visible : Visibility.Collapsed;

        if (isCustom && string.IsNullOrWhiteSpace(box.Text) && currentScale is >= MinCustomScale and <= MaxCustomScale)
        {
            box.Text = currentScale.ToString(CultureInfo.CurrentCulture);
        }
    }

    private static void PopulateTemplates(ComboBox combo, IReadOnlyList<ComboItem>? source, long initialValue)
    {
        List<ComboItem> items = [];

        if (source is not null)
        {
            foreach (ComboItem item in source)
            {
                items.Add(item);
            }
        }

        if (items.Count == 0)
        {
            items.Add(new ComboItem(-1L, "(Tidak ada template)"));
        }

        combo.ItemsSource = items;
        combo.SelectedItem =
            items.FirstOrDefault(item => item.Value is long id && id == initialValue)
            ?? items[0];
    }

    private void PopulateValues()
    {
        ViewPrefixBox.Text = _options.ViewPrefix;

        ElevationCheck.IsChecked = _options.IncludeElevation;
        FrontElevationCheck.IsChecked = _options.IncludeFrontElevation;
        PlanTopCheck.IsChecked = _options.IncludePlanTop;
        LongitudinalCheck.IsChecked = _options.IncludeLongitudinalSection;
        TransverseCheck.IsChecked = _options.IncludeTransverseSection;
        SpliceSectionsCheck.IsChecked = _options.IncludeSpliceSections;
        ThreeDCheck.IsChecked = _options.IncludeThreeD;

        SpliceToleranceBox.Text = FormatMm(_options.SpliceMergeToleranceMm > 0
            ? _options.SpliceMergeToleranceMm
            : SpliceToleranceDefaultMm);

        CreateSheetCheck.IsChecked = _options.CreateSheet;
        SheetNumberBox.Text = _options.SheetNumber;
        SheetNameBox.Text = _options.SheetName;
        ActivateSheetCheck.IsChecked = _options.ActivateSheetAfterCreate;

        IsolateElementCheck.IsChecked = _options.IsolateTargetElement;

        _lastPreset = GetEnumValue(PresetCombo, StructureViewPreset.BoredPile);
        _namingReady = true;
    }

    private void Preset_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (ViewOptionsPanel is null || !_namingReady)
        {
            return;
        }

        StructureViewPreset newPreset = GetEnumValue(PresetCombo, StructureViewPreset.BoredPile);
        StructureViewPreset oldPreset = _lastPreset;
        _lastPreset = newPreset;

        if (newPreset != oldPreset)
        {
            UpdateNamingForPreset(oldPreset, newPreset);
        }

        ApplyPresetViewDefaults();
        UpdatePresetPanels();
    }

    /// <summary>
    /// Carries the naming fields over to the newly selected preset, but only while they still hold
    /// the previous preset's defaults (or are empty). A custom prefix (e.g. the element Mark) and
    /// a manually edited sheet number / name are never overwritten.
    /// </summary>
    private void UpdateNamingForPreset(StructureViewPreset oldPreset, StructureViewPreset newPreset)
    {
        if (PresetCombo is null
            || ViewPrefixBox is null
            || SheetNumberBox is null
            || SheetNameBox is null)
        {
            return;
        }

        StructureViewRecipe oldRecipe = StructureViewRecipe.ForPreset(oldPreset);
        StructureViewRecipe newRecipe = StructureViewRecipe.ForPreset(newPreset);

        string currentPrefix = (ViewPrefixBox.Text ?? string.Empty).Trim();
        if (currentPrefix.Length == 0
            || string.Equals(currentPrefix, oldRecipe.DefaultPrefix, StringComparison.OrdinalIgnoreCase))
        {
            currentPrefix = newRecipe.DefaultPrefix;
            ViewPrefixBox.Text = currentPrefix;
        }

        string oldSheetNumber = $"S-{oldRecipe.DefaultPrefix}";
        string currentSheetNumber = (SheetNumberBox.Text ?? string.Empty).Trim();
        if (currentSheetNumber.Length == 0
            || string.Equals(currentSheetNumber, oldSheetNumber, StringComparison.OrdinalIgnoreCase))
        {
            SheetNumberBox.Text = $"S-{currentPrefix}";
        }

        string oldSheetName = oldRecipe.BuildSheetName(oldRecipe.DefaultPrefix);
        string currentSheetName = (SheetNameBox.Text ?? string.Empty).Trim();
        if (currentSheetName.Length == 0
            || string.Equals(currentSheetName, oldSheetName, StringComparison.OrdinalIgnoreCase))
        {
            SheetNameBox.Text = newRecipe.BuildSheetName(currentPrefix);
        }
    }

    /// <summary>
    /// Re-applies the recipe's default ticks whenever the preset changes, so a preset never keeps
    /// a view selection that belongs to another preset.
    /// </summary>
    private void ApplyPresetViewDefaults()
    {
        StructureViewRecipe recipe = StructureViewRecipe.ForPreset(
            GetEnumValue(PresetCombo, StructureViewPreset.BoredPile));

        foreach (StructureViewKind kind in Enum.GetValues<StructureViewKind>())
        {
            CheckBox? box = GetViewCheckBox(kind);
            if (box is not null)
            {
                box.IsChecked = recipe.HasView(kind);
            }
        }
    }

    private void UpdatePresetPanels()
    {
        StructureViewRecipe recipe = StructureViewRecipe.ForPreset(
            GetEnumValue(PresetCombo, StructureViewPreset.BoredPile));

        foreach (StructureViewKind kind in Enum.GetValues<StructureViewKind>())
        {
            CheckBox? box = GetViewCheckBox(kind);
            if (box is not null)
            {
                box.Visibility = recipe.HasView(kind) ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        UpdateSpliceToleranceState();
    }

    private CheckBox? GetViewCheckBox(StructureViewKind kind) => kind switch
    {
        StructureViewKind.SideElevation => ElevationCheck,
        StructureViewKind.FrontElevation => FrontElevationCheck,
        StructureViewKind.PlanTop => PlanTopCheck,
        StructureViewKind.LongitudinalSection => LongitudinalCheck,
        StructureViewKind.TransverseSection => TransverseCheck,
        StructureViewKind.SpliceSections => SpliceSectionsCheck,
        StructureViewKind.ThreeD => ThreeDCheck,
        _ => null
    };

    private void SpliceSections_Changed(object sender, RoutedEventArgs e)
    {
        if (SpliceTolerancePanel is null || SpliceToleranceBox is null)
        {
            return;
        }

        UpdateSpliceToleranceState();
    }

    private void UpdateSpliceToleranceState()
    {
        bool presetUsesSplices = StructureViewRecipe
            .ForPreset(GetEnumValue(PresetCombo, StructureViewPreset.BoredPile))
            .HasView(StructureViewKind.SpliceSections);

        bool enabled = presetUsesSplices && SpliceSectionsCheck.IsChecked == true;

        SpliceTolerancePanel.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        SpliceToleranceBox.IsEnabled = enabled;
    }

    private void CreateSheet_Changed(object sender, RoutedEventArgs e)
    {
        if (SheetOptionsPanel is null)
        {
            return;
        }

        UpdateSheetOptionsPanel();
    }

    private void UpdateSheetOptionsPanel()
    {
        SheetOptionsPanel.Visibility = CreateSheetCheck.IsChecked == true
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void Create_Click(object sender, RoutedEventArgs e)
    {
        ResetValidation();

        List<string> problems = [];

        StructureViewPreset preset = GetEnumValue(PresetCombo, StructureViewPreset.BoredPile);

        int elevationScale = ReadScale(
            ElevationScaleCombo, ElevationCustomScaleBox, "Tampak", _options.ElevationScale, problems);
        int sectionScale = ReadScale(
            SectionScaleCombo, SectionCustomScaleBox, "Potongan", _options.SectionScale, problems);
        int threeDScale = ReadScale(
            ThreeDScaleCombo, ThreeDCustomScaleBox, "3D", _options.ThreeDScale, problems);

        string viewPrefix = (ViewPrefixBox.Text ?? string.Empty).Trim();
        if (viewPrefix.Length == 0)
        {
            MarkInvalid(ViewPrefixBox);
            problems.Add("Prefix Nama View tidak boleh kosong.");
        }

        bool includeElevation = ElevationCheck.IsChecked == true;
        bool includeFrontElevation = FrontElevationCheck.IsChecked == true;
        bool includePlanTop = PlanTopCheck.IsChecked == true;
        bool includeLongitudinal = LongitudinalCheck.IsChecked == true;
        bool includeTransverse = TransverseCheck.IsChecked == true;
        bool includeSpliceSections = SpliceSectionsCheck.IsChecked == true;
        bool includeThreeD = ThreeDCheck.IsChecked == true;

        StructureViewRecipe recipe = StructureViewRecipe.ForPreset(preset);

        bool anyRelevantViewSelected = recipe.Views.Any(kind => GetViewCheckBox(kind)?.IsChecked == true);
        if (!anyRelevantViewSelected)
        {
            problems.Add($"Pilih minimal satu view untuk {GetPresetDisplayName(preset)}.");
        }

        double spliceTolerance = _options.SpliceMergeToleranceMm;
        bool presetUsesSplices = recipe.HasView(StructureViewKind.SpliceSections);

        if (presetUsesSplices && includeSpliceSections)
        {
            spliceTolerance = ReadTolerance(SpliceToleranceBox, problems);
        }

        bool createSheet = CreateSheetCheck.IsChecked == true;
        string sheetNumber = (SheetNumberBox.Text ?? string.Empty).Trim();
        string sheetName = (SheetNameBox.Text ?? string.Empty).Trim();

        if (createSheet && sheetNumber.Length == 0)
        {
            MarkInvalid(SheetNumberBox);
            problems.Add("Nomor Sheet tidak boleh kosong bila sheet otomatis dibuat.");
        }

        if (problems.Count > 0)
        {
            ShowValidation(string.Join(" ", problems));
            _firstInvalidField?.Focus();
            return;
        }

        if (sheetName.Length == 0)
        {
            sheetName = _options.SheetName;
        }

        _options.Preset = preset;
        _options.ViewPrefix = viewPrefix;
        _options.ElevationScale = elevationScale;
        _options.SectionScale = sectionScale;
        _options.ThreeDScale = threeDScale;
        _options.ElevationTemplateIdValue = GetChoiceValue(ElevationTemplateCombo);
        _options.SectionTemplateIdValue = GetChoiceValue(SectionTemplateCombo);
        _options.ThreeDTemplateIdValue = GetChoiceValue(ThreeDTemplateCombo);
        _options.IsolateTargetElement = IsolateElementCheck.IsChecked == true;

        _options.IncludeElevation = includeElevation;
        _options.IncludeFrontElevation = includeFrontElevation;
        _options.IncludePlanTop = includePlanTop;
        _options.IncludeLongitudinalSection = includeLongitudinal;
        _options.IncludeTransverseSection = includeTransverse;
        _options.IncludeSpliceSections = includeSpliceSections;
        _options.IncludeThreeD = includeThreeD;
        _options.SpliceMergeToleranceMm = spliceTolerance;

        _options.CreateSheet = createSheet;
        _options.TitleBlockTypeIdValue = GetChoiceValue(TitleBlockCombo);
        _options.SheetNumber = sheetNumber;
        _options.SheetName = sheetName;
        _options.ActivateSheetAfterCreate = ActivateSheetCheck.IsChecked == true;

        DialogResult = true;
    }

    private double ReadTolerance(TextBox box, List<string> problems)
    {
        string text = (box.Text ?? string.Empty).Trim();

        if (!TryParseNumber(text, out double value))
        {
            MarkInvalid(box);
            problems.Add("Toleransi gabung sambungan harus berupa angka (misalnya 300).");
            return SpliceToleranceDefaultMm;
        }

        if (value < SpliceToleranceMinMm || value > SpliceToleranceMaxMm)
        {
            MarkInvalid(box);
            problems.Add(
                $"Toleransi gabung sambungan harus di antara {SpliceToleranceMinMm:0} dan {SpliceToleranceMaxMm:0} mm.");
            return Math.Clamp(value, SpliceToleranceMinMm, SpliceToleranceMaxMm);
        }

        return value;
    }

    private int ReadScale(ComboBox combo, TextBox customBox, string viewLabel, int fallback, List<string> problems)
    {
        if (combo.SelectedItem is ComboItem { Value: int value } && value != CustomScaleValue)
        {
            return value;
        }

        string text = (customBox.Text ?? string.Empty).Trim();

        bool parsed = int.TryParse(text, NumberStyles.Integer, CultureInfo.CurrentCulture, out int custom)
            || int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out custom);

        if (!parsed || custom < MinCustomScale || custom > MaxCustomScale)
        {
            MarkInvalid(customBox);
            problems.Add(
                $"Skala kustom {viewLabel} harus berupa angka bulat antara {MinCustomScale} hingga {MaxCustomScale}.");
            return fallback;
        }

        return custom;
    }

    private static bool TryParseNumber(string text, out double value)
    {
        value = 0.0;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        const NumberStyles styles = NumberStyles.Float;

        if (double.TryParse(text, styles, CultureInfo.CurrentCulture, out value))
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        if (double.TryParse(text, styles, CultureInfo.InvariantCulture, out value))
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        return false;
    }

    private void MarkInvalid(TextBox box)
    {
        box.BorderBrush = (Brush)FindResource("ErrorBorderBrush");
        box.Background = (Brush)FindResource("ErrorPanelBrush");
        _firstInvalidField ??= box;
    }

    private void ShowValidation(string message)
    {
        ValidationText.Text = message;
        ValidationPanel.Visibility = Visibility.Visible;
    }

    private void ResetValidation()
    {
        _firstInvalidField = null;

        ValidationPanel.Visibility = Visibility.Collapsed;
        ValidationText.Text = string.Empty;

        ViewPrefixBox.ClearValue(Control.BorderBrushProperty);
        ViewPrefixBox.ClearValue(Control.BackgroundProperty);
        SpliceToleranceBox.ClearValue(Control.BorderBrushProperty);
        SpliceToleranceBox.ClearValue(Control.BackgroundProperty);
        SheetNumberBox.ClearValue(Control.BorderBrushProperty);
        SheetNumberBox.ClearValue(Control.BackgroundProperty);
        ElevationCustomScaleBox.ClearValue(Control.BorderBrushProperty);
        ElevationCustomScaleBox.ClearValue(Control.BackgroundProperty);
        SectionCustomScaleBox.ClearValue(Control.BorderBrushProperty);
        SectionCustomScaleBox.ClearValue(Control.BackgroundProperty);
        ThreeDCustomScaleBox.ClearValue(Control.BorderBrushProperty);
        ThreeDCustomScaleBox.ClearValue(Control.BackgroundProperty);
    }

    private static T GetEnumValue<T>(ComboBox combo, T fallback)
        where T : struct, Enum
    {
        return combo.SelectedItem is ComboItem { Value: T value } ? value : fallback;
    }

    private static string GetPresetDisplayName(StructureViewPreset preset) => preset switch
    {
        StructureViewPreset.BoredPile => "Bored Pile",
        StructureViewPreset.PileCap => "Pile Cap",
        StructureViewPreset.Kolom => "Kolom",
        StructureViewPreset.Pierhead => "Pierhead",
        StructureViewPreset.PedestalLrb => "Pedestal LRB",
        _ => "elemen ini"
    };

    private static long GetChoiceValue(ComboBox combo)
    {
        return combo.SelectedItem is ComboItem { Value: long value } ? value : -1L;
    }

    private static string FormatMm(double value) => value.ToString("0.###", CultureInfo.CurrentCulture);
}
