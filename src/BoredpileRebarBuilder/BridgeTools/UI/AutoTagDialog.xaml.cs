using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BoredpileRebarBuilder.BridgeTools.Models;

namespace BoredpileRebarBuilder.BridgeTools.UI;

/// <summary>Lightweight combo entry used by <see cref="AutoTagDialog"/> (Value is an enum or an ElementId.Value).</summary>
public sealed class ComboItem
{
    public ComboItem(object value, string label)
    {
        Value = value;
        Label = label;
    }

    public object Value { get; }

    public string Label { get; }

    public override string ToString() => Label;
}

/// <summary>Rebar tag type option shown in the dialog.</summary>
public sealed class RebarTagTypeChoice
{
    public RebarTagTypeChoice(long value, string displayName)
    {
        Value = value;
        DisplayName = displayName;
    }

    public long Value { get; }

    public string DisplayName { get; }

    public override string ToString() => DisplayName;
}

/// <summary>Multi-Rebar Annotation type option shown in the dialog.</summary>
public sealed class MraTypeChoice
{
    public MraTypeChoice(long value, string displayName)
    {
        Value = value;
        DisplayName = displayName;
    }

    public long Value { get; }

    public string DisplayName { get; }

    public override string ToString() => DisplayName;
}

public partial class AutoTagDialog : Window
{
    private const double HostOffsetMaxMm = 250.0;
    private const double SpacingMaxMm = 150.0;
    private const double MraTagOffsetMaxMm = 50.0;

    private readonly TaggingOptions _options;
    private readonly int _selectionCount;

    private TextBox? _firstInvalidField;

    public AutoTagDialog(
        TaggingOptions options,
        IReadOnlyList<RebarTagTypeChoice>? tagTypes,
        IReadOnlyList<MraTypeChoice>? mraTypes,
        int selectionCount)
    {
        InitializeComponent();

        _options = options ?? throw new ArgumentNullException(nameof(options));
        _selectionCount = Math.Max(0, selectionCount);

        PopulateStrategies();
        PopulateTagTypes(tagTypes);
        PopulateMraTypes(mraTypes);
        PopulateScopes();
        PopulatePlacementModes();
        PopulateLeaderStyles();
        PopulateValues();
        PopulateSpacingPresets();

        UpdateSubtitle();
    }

    private void PopulateStrategies()
    {
        List<ComboItem> items =
        [
            new(HybridStrategy.AutoHybrid, "Otomatis - Hybrid (MRA + Tag)"),
            new(HybridStrategy.MraOnly, "Hanya MRA"),
            new(HybridStrategy.CategoryTagOnly, "Hanya Tag Kategori")
        ];

        StrategyCombo.ItemsSource = items;
        StrategyCombo.SelectedItem =
            items.FirstOrDefault(item => item.Value is HybridStrategy strategy && strategy == _options.Strategy)
            ?? items[0];
    }

    private void PopulateTagTypes(IReadOnlyList<RebarTagTypeChoice>? source)
    {
        List<ComboItem> items = [];
        if (source is not null)
        {
            foreach (RebarTagTypeChoice choice in source)
            {
                items.Add(new ComboItem(choice.Value, choice.DisplayName));
            }
        }

        if (items.Count == 0)
        {
            items.Add(new ComboItem(-1L, "(Belum dimuat)"));
        }

        TagTypeCombo.ItemsSource = items;
        TagTypeCombo.SelectedItem =
            items.FirstOrDefault(item => item.Value is long id && id == _options.TagTypeIdValue)
            ?? items[0];
    }

    private void PopulateMraTypes(IReadOnlyList<MraTypeChoice>? source)
    {
        List<ComboItem> items = [];
        if (source is not null)
        {
            foreach (MraTypeChoice choice in source)
            {
                items.Add(new ComboItem(choice.Value, choice.DisplayName));
            }
        }

        if (items.Count == 0)
        {
            items.Add(new ComboItem(-1L, "(Belum dimuat)"));
        }

        MraTypeCombo.ItemsSource = items;
        MraTypeCombo.SelectedItem =
            items.FirstOrDefault(item => item.Value is long id && id == _options.MraTypeIdValue)
            ?? items[0];
    }

    private void PopulateScopes()
    {
        List<ComboItem> items =
        [
            new(TaggingScope.ActiveView, "View Aktif"),
            new(TaggingScope.SelectedRebars, "Tulangan Terpilih"),
            new(TaggingScope.SelectedHosts, "Elemen Beton Terpilih")
        ];

        ScopeCombo.ItemsSource = items;
        ScopeCombo.SelectedItem =
            items.FirstOrDefault(item => item.Value is TaggingScope scope && scope == _options.Scope)
            ?? items[0];
    }

    private void PopulatePlacementModes()
    {
        List<ComboItem> items =
        [
            new(PlacementMode.OutsideHostRails, "Potongan / Tampak - Di Luar Beton"),
            new(PlacementMode.PlanLocalOffset, "Denah / Pelat - Dekat Tulangan")
        ];

        PlacementCombo.ItemsSource = items;
        PlacementCombo.SelectedItem =
            items.FirstOrDefault(item => item.Value is PlacementMode mode && mode == _options.PlacementMode)
            ?? items[0];
    }

    private void PopulateLeaderStyles()
    {
        List<ComboItem> items =
        [
            new(LeaderStyle.OrthogonalElbow, "Siku Ortogonal (Rapi)"),
            new(LeaderStyle.Straight, "Garis Lurus"),
            new(LeaderStyle.NoLeader, "Tanpa Leader")
        ];

        LeaderCombo.ItemsSource = items;
        LeaderCombo.SelectedItem =
            items.FirstOrDefault(item => item.Value is LeaderStyle style && style == _options.LeaderStyle)
            ?? items[0];
    }

    private void PopulateValues()
    {
        HostOffsetBox.Text = FormatMm(_options.HostOffsetMm);
        TagGapBox.Text = FormatMm(_options.TagSpacingMm);
        TierStepBox.Text = FormatMm(_options.TierStepMm);
        MraTagOffsetBox.Text = FormatMm(_options.MraTagOffsetMm);

        SkipTaggedCheck.IsChecked = _options.SkipAlreadyTagged;
        IncludeSystemCheck.IsChecked = _options.IncludeRebarInSystem;
        AvoidInteriorCheck.IsChecked = _options.AvoidConcreteHostInterior;
        OneTagPerTypeCheck.IsChecked = _options.OneTagPerRebarType;
    }

    private void PopulateSpacingPresets()
    {
        List<ComboItem> items =
        [
            new(SpacingPreset.Compact, "Rapat (5 / 1,5 / 5 mm)"),
            new(SpacingPreset.Standard, "Standar (8 / 2,5 / 7 mm)"),
            new(SpacingPreset.Spacious, "Lega (12 / 4 / 10 mm)"),
            new(SpacingPreset.Custom, "Kustom (atur manual)")
        ];

        SpacingPreset initial = ResolveInitialSpacingPreset();

        SpacingPresetCombo.ItemsSource = items;
        SpacingPresetCombo.SelectedItem =
            items.FirstOrDefault(item => item.Value is SpacingPreset preset && preset == initial)
            ?? items[1];
    }

    private SpacingPreset ResolveInitialSpacingPreset()
    {
        if (_options.SpacingPreset == SpacingPreset.Custom)
        {
            return SpacingPreset.Custom;
        }

        (double hostOffset, double tagGap, double tierStep) =
            TaggingOptions.GetPresetValues(_options.SpacingPreset);

        bool matchesStoredValues =
            IsSameValue(hostOffset, _options.HostOffsetMm) &&
            IsSameValue(tagGap, _options.TagSpacingMm) &&
            IsSameValue(tierStep, _options.TierStepMm);

        if (matchesStoredValues)
        {
            return _options.SpacingPreset;
        }

        // Legacy settings.json may hold values that belong to no preset (e.g. 2/2/2).
        return TaggingOptions.DetectPreset(_options.HostOffsetMm, _options.TagSpacingMm, _options.TierStepMm);
    }

    private static bool IsSameValue(double left, double right) => Math.Abs(left - right) <= 0.001;

    private void UpdateSubtitle()
    {
        string selection = _selectionCount == 0
            ? "belum ada elemen dipilih"
            : $"{_selectionCount} elemen dipilih";

        SubtitleText.Text = $"Penandaan tulangan jembatan  ·  {selection}";
    }

    private void SpacingPreset_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (SpacingPresetCombo is null || CustomSpacingPanel is null || SpacingHint is null)
        {
            return;
        }

        SpacingPreset preset = GetEnumValue(SpacingPresetCombo, SpacingPreset.Standard);

        if (preset == SpacingPreset.Custom)
        {
            CustomSpacingPanel.Visibility = Visibility.Visible;
            SpacingHint.Text =
                "Atur jarak dari beton, celah antar tag, dan jarak baris secara manual (mm di kertas).";
            return;
        }

        CustomSpacingPanel.Visibility = Visibility.Collapsed;
        SpacingHint.Text = "Jarak dalam mm di kertas cetak (otomatis menyesuaikan skala view).";

        (double hostOffset, double tagGap, double tierStep) = TaggingOptions.GetPresetValues(preset);
        HostOffsetBox.Text = FormatMm(hostOffset);
        TagGapBox.Text = FormatMm(tagGap);
        TierStepBox.Text = FormatMm(tierStep);
    }

    private void Strategy_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (StrategyHint is null)
        {
            return;
        }

        StrategyHint.Text = GetEnumValue(StrategyCombo, HybridStrategy.AutoHybrid) switch
        {
            HybridStrategy.MraOnly =>
                "Hanya anotasi - tulangan yang tidak bisa memakai MRA akan dilewati.",
            HybridStrategy.CategoryTagOnly =>
                "Satu tag per tulangan atau set tulangan, tanpa anotasi.",
            _ =>
                "MRA untuk kelompok tulangan, dengan tag kategori sebagai cadangan."
        };
    }

    private void Scope_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (ScopeHint is null)
        {
            return;
        }

        ScopeHint.Text = GetEnumValue(ScopeCombo, TaggingScope.ActiveView) switch
        {
            TaggingScope.SelectedRebars =>
                "Hanya menandai tulangan pada pilihan saat ini.",
            TaggingScope.SelectedHosts =>
                "Menandai tulangan di dalam elemen beton yang dipilih.",
            _ =>
                "Menandai semua tulangan yang terlihat di view aktif."
        };
    }

    private void Run_Click(object sender, RoutedEventArgs e)
    {
        ResetValidation();

        List<string> problems = [];

        SpacingPreset preset = GetEnumValue(SpacingPresetCombo, SpacingPreset.Standard);

        double hostOffset;
        double tagGap;
        double tierStep;

        if (preset == SpacingPreset.Custom)
        {
            hostOffset = ReadLength(HostOffsetBox, 0.0, HostOffsetMaxMm, "Jarak Beton", problems);
            tagGap = ReadLength(TagGapBox, 0.0, SpacingMaxMm, "Celah Tag", problems);
            tierStep = ReadLength(TierStepBox, 0.0, SpacingMaxMm, "Jarak Baris", problems);
        }
        else
        {
            (hostOffset, tagGap, tierStep) = TaggingOptions.GetPresetValues(preset);
        }

        double mraTagOffset = ReadLength(MraTagOffsetBox, 0.0, MraTagOffsetMaxMm, "Jarak Tag MRA", problems);

        HybridStrategy strategy = GetEnumValue(StrategyCombo, HybridStrategy.AutoHybrid);
        TaggingScope scope = GetEnumValue(ScopeCombo, TaggingScope.ActiveView);
        long tagTypeId = GetChoiceValue(TagTypeCombo);
        long mraTypeId = GetChoiceValue(MraTypeCombo);

        bool hasTagType = tagTypeId > 0;
        bool hasMraType = mraTypeId > 0;

        if (strategy == HybridStrategy.MraOnly && !hasMraType)
        {
            problems.Add("Strategi Hanya MRA membutuhkan tipe Multi-Rebar Annotation - belum ada yang dimuat di proyek ini.");
        }
        else if (strategy == HybridStrategy.CategoryTagOnly && !hasTagType)
        {
            problems.Add("Strategi Hanya Tag Kategori membutuhkan tipe Rebar Tag - muat keluarga rebar tag terlebih dahulu.");
        }
        else if (strategy == HybridStrategy.AutoHybrid && !hasTagType && !hasMraType)
        {
            problems.Add("Belum ada tipe Rebar Tag atau Multi-Rebar Annotation yang dimuat. Muat salah satunya lalu coba lagi.");
        }

        if (scope != TaggingScope.ActiveView && _selectionCount == 0)
        {
            problems.Add(scope == TaggingScope.SelectedRebars
                ? "Belum ada yang dipilih. Pilih tulangan di model, atau ubah cakupan ke View Aktif."
                : "Belum ada yang dipilih. Pilih elemen betonnya, atau ubah cakupan ke View Aktif.");
        }

        if (problems.Count > 0)
        {
            ShowValidation(string.Join(" ", problems));
            _firstInvalidField?.Focus();
            return;
        }

        _options.Strategy = strategy;
        _options.Scope = scope;
        _options.PlacementMode = GetEnumValue(PlacementCombo, PlacementMode.OutsideHostRails);
        _options.LeaderStyle = GetEnumValue(LeaderCombo, LeaderStyle.OrthogonalElbow);
        _options.TagTypeIdValue = tagTypeId;
        _options.MraTypeIdValue = mraTypeId;
        _options.SpacingPreset = preset;
        _options.HostOffsetMm = hostOffset;
        _options.TagSpacingMm = tagGap;
        _options.TierStepMm = tierStep;
        _options.MraTagOffsetMm = mraTagOffset;
        _options.SkipAlreadyTagged = SkipTaggedCheck.IsChecked == true;
        _options.IncludeRebarInSystem = IncludeSystemCheck.IsChecked == true;
        _options.AvoidConcreteHostInterior = AvoidInteriorCheck.IsChecked == true;
        _options.OneTagPerRebarType = OneTagPerTypeCheck.IsChecked == true;

        DialogResult = true;
    }

    private double ReadLength(TextBox box, double min, double max, string label, List<string> problems)
    {
        string text = (box.Text ?? string.Empty).Trim();

        if (!TryParseNumber(text, out double value))
        {
            MarkInvalid(box);
            problems.Add($"{label} harus berupa angka (misalnya 8 atau 7.5).");
            return min;
        }

        if (value < min || value > max)
        {
            MarkInvalid(box);
            problems.Add($"{label} harus di antara {min:0} dan {max:0} mm.");
            return Math.Clamp(value, min, max);
        }

        return value;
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

        HostOffsetBox.ClearValue(Control.BorderBrushProperty);
        HostOffsetBox.ClearValue(Control.BackgroundProperty);
        TagGapBox.ClearValue(Control.BorderBrushProperty);
        TagGapBox.ClearValue(Control.BackgroundProperty);
        TierStepBox.ClearValue(Control.BorderBrushProperty);
        TierStepBox.ClearValue(Control.BackgroundProperty);
        MraTagOffsetBox.ClearValue(Control.BorderBrushProperty);
        MraTagOffsetBox.ClearValue(Control.BackgroundProperty);
    }

    private static T GetEnumValue<T>(ComboBox combo, T fallback)
        where T : struct, Enum
    {
        return combo.SelectedItem is ComboItem { Value: T value } ? value : fallback;
    }

    private static long GetChoiceValue(ComboBox combo)
    {
        return combo.SelectedItem is ComboItem { Value: long value } ? value : -1L;
    }

    private static string FormatMm(double value) => value.ToString("0.###", CultureInfo.CurrentCulture);
}
