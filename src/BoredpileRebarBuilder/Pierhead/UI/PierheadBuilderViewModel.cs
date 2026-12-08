using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using BoredpileRebarBuilder.Pierhead.Core;
using BoredpileRebarBuilder.Pierhead.Models;
using BoredpileRebarBuilder.Pierhead.Services;
using Microsoft.Win32;

namespace BoredpileRebarBuilder.Pierhead.UI;

internal sealed class PierheadRelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    public PierheadRelayCommand(Action execute, Func<bool>? canExecute = null)
        : this(_ => execute(), canExecute is null ? null : _ => canExecute())
    {
    }

    public PierheadRelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;

    public void Execute(object? parameter) => _execute(parameter);

    public static void RaiseCanExecuteChanged() => CommandManager.InvalidateRequerySuggested();
}

public sealed class PierheadMarkBreakdownRow
{
    public string Mark { get; init; } = string.Empty;
    public string DiameterDisplay { get; init; } = string.Empty;
    public int Sets { get; init; }
    public int Bars { get; init; }
    public string BarsDisplay { get; init; } = string.Empty;
    public string LengthRangeDisplay { get; init; } = string.Empty;
    public string WeightKgDisplay { get; init; } = string.Empty;
}

public sealed class PierheadMarkConfigItem : INotifyPropertyChanged
{
    private readonly Action _onChanged;
    private bool _enabled;
    private double _diameter_mm;
    private byte _colorR;
    private byte _colorG;
    private byte _colorB;
    private string _description;
    private SolidColorBrush _colorBrush;

    public PierheadMarkConfigItem(PierheadMarkConfig source, Action onChanged)
    {
        _onChanged = onChanged ?? throw new ArgumentNullException(nameof(onChanged));
        Mark = source.Mark;
        _enabled = source.Enabled;
        _diameter_mm = source.Diameter_mm;
        _colorR = source.ColorR;
        _colorG = source.ColorG;
        _colorB = source.ColorB;
        _description = source.Description ?? string.Empty;
        _colorBrush = CreateFrozenBrush(_colorR, _colorG, _colorB);
    }

    public string Mark { get; }

    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value) return;
            _enabled = value;
            OnPropertyChanged();
            _onChanged();
        }
    }

    public double Diameter_mm
    {
        get => _diameter_mm;
        set
        {
            if (Math.Abs(_diameter_mm - value) < 1e-6) return;
            _diameter_mm = value;
            OnPropertyChanged();
            _onChanged();
        }
    }

    public byte ColorR
    {
        get => _colorR;
        set
        {
            if (_colorR == value) return;
            _colorR = value;
            OnPropertyChanged();
            UpdateColorBrush();
            _onChanged();
        }
    }

    public byte ColorG
    {
        get => _colorG;
        set
        {
            if (_colorG == value) return;
            _colorG = value;
            OnPropertyChanged();
            UpdateColorBrush();
            _onChanged();
        }
    }

    public byte ColorB
    {
        get => _colorB;
        set
        {
            if (_colorB == value) return;
            _colorB = value;
            OnPropertyChanged();
            UpdateColorBrush();
            _onChanged();
        }
    }

    public SolidColorBrush ColorBrush
    {
        get => _colorBrush;
        private set
        {
            _colorBrush = value;
            OnPropertyChanged();
        }
    }

    public string Description
    {
        get => _description;
        set
        {
            string next = value ?? string.Empty;
            if (_description == next) return;
            _description = next;
            OnPropertyChanged();
        }
    }

    public PierheadMarkConfig ToModel() => new()
    {
        Mark = Mark,
        Enabled = Enabled,
        Diameter_mm = Diameter_mm,
        ColorR = ColorR,
        ColorG = ColorG,
        ColorB = ColorB,
        Description = Description
    };

    private void UpdateColorBrush()
    {
        ColorBrush = CreateFrozenBrush(_colorR, _colorG, _colorB);
    }

    private static SolidColorBrush CreateFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        if (brush.CanFreeze) brush.Freeze();
        return brush;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class PierheadBuilderViewModel : INotifyPropertyChanged
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");

    private readonly PierheadPresetService _presetService = new();
    private PierheadRebarConfig _workingConfig = PierheadRebarConfig.CreateHbr2P147SDefault();
    private bool _isLoading;

    private PierheadGeometryInfo _primaryGeometry;
    private string _presetName = "HBR2-Pierhead-P147S";
    private string? _selectedPresetName;

    // General & Cover
    private double _cover_mm = 50.0;
    private double _spacing_mm = 150.0;
    private string _partitionPrefix = "Pierhead-";
    private bool _replaceExistingBuilderBars = true;
    private bool _create3DColorFilters = true;
    private bool _enableCanHostRebarAutoFix = true;

    // Diameters & Hook Settings
    private double _d19_mm = 19.0;
    private double _d32_mm = 32.0;
    private double _d19SeismicHookLength_mm = 150.0;
    private double _d32StandardHookLength_mm = 0.0;
    private string _stirrup135HookName = "Stirrup/Tie Seismic - 135 deg.";
    private string _standard135HookName = "Standard - 135 deg.";
    private double _h5_LegLength_mm = 800.0;

    // Mark Quantities
    private int _h1_1_Count = 19;
    private int _h1a_PairsPerSide = 12;
    private int _h1_2b_CountPerSide = 12;
    private int _h1_2c_Count = 19;
    private int _h2_1_Count = 34;
    private int _h2_2_Count = 14;
    private int _h3_Count = 24;
    private int _h4_1_LevelsPerSide = 6;
    private int _h4_2_LevelsPerSide = 9;
    private int _h4a_1_LevelsPerWeb = 3;
    private int _h4a_2_LevelsPerWeb = 5;
    private int _h5a_LevelsPerSide = 6;
    private int _h5b_LevelsPerSide = 9;
    private int _h6_1_CountPerWebPerSide = 12;
    private int _h6_2_CountPerWeb = 19;
    private bool _h6_1a_Enabled = true;
    private int _h7_CountPerLayer = 43;

    // Web Y offsets & H7 Layer Zs
    private List<double> _webYOffsets_mm = new() { -1550.0, -517.0, 517.0, 1550.0 };
    private List<double> _h7_LayerZs_mm = new() { 2150.0, 1620.0 };
    private string _webYOffsetsText = "-1550, -517, 517, 1550";
    private string _h7LayerZsText = "2150, 1620";

    // Batch CSV state
    private string? _batchCsvPath;
    private string _batchCsvStatusText = "Belum ada Batch CSV dimuat";

    // Live calculation outputs
    private PierheadPlan? _currentPlan;
    private int _totalSets;
    private int _varyingSets;
    private int _totalBars;
    private double _estimatedD19Kg;
    private double _estimatedD32Kg;
    private double _estimatedTotalKg;
    private double _minClearCoverMm;
    private int _coverViolationCount;
    private bool _isCoverPassing = true;
    private string _statusBadgeText = "PASS";
    private string _warningsText = string.Empty;
    private bool _hasWarnings;

    public PierheadBuilderViewModel(
        IReadOnlyList<PierheadGeometryInfo> pierheads,
        PierheadRebarConfig? initialConfig = null)
    {
        IReadOnlyList<PierheadGeometryInfo> hostList = pierheads is { Count: > 0 }
            ? pierheads
            : new[] { PierheadGeometryInfo.CreateHbr2P147SSample() };

        SelectedHosts = new ObservableCollection<PierheadGeometryInfo>(hostList);
        _primaryGeometry = SelectedHosts[0];

        PresetNames = new ObservableCollection<string>();
        MarkBreakdowns = new ObservableCollection<PierheadMarkBreakdownRow>();
        MarkConfigItems = new ObservableCollection<PierheadMarkConfigItem>();
        Warnings = new ObservableCollection<string>();

        LoadPresetCommand = new PierheadRelayCommand(LoadPreset, () => !string.IsNullOrWhiteSpace(SelectedPresetName));
        SavePresetCommand = new PierheadRelayCommand(SavePreset, () => !string.IsNullOrWhiteSpace(PresetName));
        DeletePresetCommand = new PierheadRelayCommand(DeletePreset, () => !string.IsNullOrWhiteSpace(SelectedPresetName));
        ResetDefaultCommand = new PierheadRelayCommand(ResetDefault);
        ImportPresetCommand = new PierheadRelayCommand(ImportPreset);
        ExportPresetCommand = new PierheadRelayCommand(ExportPreset);
        LoadBatchCsvCommand = new PierheadRelayCommand(LoadBatchCsv);
        GenerateSampleBatchCsvCommand = new PierheadRelayCommand(GenerateSampleBatchCsv);
        EnableAllMarksCommand = new PierheadRelayCommand(EnableAllMarks);
        ResetMarkConfigsCommand = new PierheadRelayCommand(ResetMarkConfigs);

        RefreshPresetList();
        ApplyConfig(initialConfig ?? PierheadRebarConfig.CreateHbr2P147SDefault());
    }

    public ObservableCollection<PierheadGeometryInfo> SelectedHosts { get; }
    public ObservableCollection<string> PresetNames { get; }
    public ObservableCollection<PierheadMarkBreakdownRow> MarkBreakdowns { get; }
    public ObservableCollection<PierheadMarkConfigItem> MarkConfigItems { get; }
    public ObservableCollection<string> Warnings { get; }

    public ICommand LoadPresetCommand { get; }
    public ICommand SavePresetCommand { get; }
    public ICommand DeletePresetCommand { get; }
    public ICommand ResetDefaultCommand { get; }
    public ICommand ImportPresetCommand { get; }
    public ICommand ExportPresetCommand { get; }
    public ICommand LoadBatchCsvCommand { get; }
    public ICommand GenerateSampleBatchCsvCommand { get; }
    public ICommand EnableAllMarksCommand { get; }
    public ICommand ResetMarkConfigsCommand { get; }

    public PierheadGeometryInfo PrimaryGeometry
    {
        get => _primaryGeometry;
        set
        {
            if (value is null || ReferenceEquals(_primaryGeometry, value)) return;
            _primaryGeometry = value;
            OnPropertyChanged();
            NotifyHostChanged();
            RecalculatePlan();
        }
    }

    public string HostCountText =>
        SelectedHosts.Count == 1
            ? $"Tunggal: {PrimaryGeometry.HostName}"
            : $"Batch: {SelectedHosts.Count} pierhead terpilih";

    public string HostDimensionsText =>
        $"X: {PrimaryGeometry.TopWidthX_mm.ToString("N0", IdCulture)} / {PrimaryGeometry.MidWidthX_mm.ToString("N0", IdCulture)} / {PrimaryGeometry.BottomWidthX_mm.ToString("N0", IdCulture)} mm  |  " +
        $"Y: {PrimaryGeometry.TopWidthY_mm.ToString("N0", IdCulture)} / {PrimaryGeometry.BottomWidthY_mm.ToString("N0", IdCulture)} mm  |  " +
        $"H: {PrimaryGeometry.TotalHeight_mm.ToString("N0", IdCulture)} mm";

    public string ActiveHostXSummaryText =>
        $"{PrimaryGeometry.TopWidthX_mm.ToString("N0", IdCulture)} / {PrimaryGeometry.MidWidthX_mm.ToString("N0", IdCulture)} / {PrimaryGeometry.BottomWidthX_mm.ToString("N0", IdCulture)} mm";

    public string ActiveHostYSummaryText =>
        $"{PrimaryGeometry.TopWidthY_mm.ToString("N0", IdCulture)} / {PrimaryGeometry.BottomWidthY_mm.ToString("N0", IdCulture)} mm";

    public string ActiveHostHeightSummaryText =>
        $"{PrimaryGeometry.LowerHaunchHeight_mm.ToString("N0", IdCulture)} / {PrimaryGeometry.UpperBlockHeight_mm.ToString("N0", IdCulture)} / {PrimaryGeometry.TotalHeight_mm.ToString("N0", IdCulture)} mm";

    public string ActiveHostPierTagText =>
        string.IsNullOrWhiteSpace(PrimaryGeometry.PierTag)
            ? (string.IsNullOrWhiteSpace(PrimaryGeometry.HostName) ? "-" : PrimaryGeometry.HostName)
            : PrimaryGeometry.PierTag;

    public string PresetName
    {
        get => _presetName;
        set
        {
            if (SetField(ref _presetName, value ?? string.Empty))
                PierheadRelayCommand.RaiseCanExecuteChanged();
        }
    }

    public string? SelectedPresetName
    {
        get => _selectedPresetName;
        set
        {
            if (SetField(ref _selectedPresetName, value))
            {
                if (!string.IsNullOrWhiteSpace(value))
                    PresetName = value;
                PierheadRelayCommand.RaiseCanExecuteChanged();
            }
        }
    }

    // General & Cover
    public double Cover_mm
    {
        get => _cover_mm;
        set => SetAndRecalc(ref _cover_mm, value);
    }

    public double Spacing_mm
    {
        get => _spacing_mm;
        set => SetAndRecalc(ref _spacing_mm, value);
    }

    public string PartitionPrefix
    {
        get => _partitionPrefix;
        set => SetField(ref _partitionPrefix, value ?? string.Empty);
    }

    public bool ReplaceExistingBuilderBars
    {
        get => _replaceExistingBuilderBars;
        set => SetField(ref _replaceExistingBuilderBars, value);
    }

    public bool Create3DColorFilters
    {
        get => _create3DColorFilters;
        set => SetField(ref _create3DColorFilters, value);
    }

    public bool EnableCanHostRebarAutoFix
    {
        get => _enableCanHostRebarAutoFix;
        set => SetField(ref _enableCanHostRebarAutoFix, value);
    }

    // Diameters & Hook Settings
    public double D19_mm
    {
        get => _d19_mm;
        set => SetAndRecalc(ref _d19_mm, value);
    }

    public double D32_mm
    {
        get => _d32_mm;
        set => SetAndRecalc(ref _d32_mm, value);
    }

    public double D19SeismicHookLength_mm
    {
        get => _d19SeismicHookLength_mm;
        set => SetAndRecalc(ref _d19SeismicHookLength_mm, value);
    }

    public double D32StandardHookLength_mm
    {
        get => _d32StandardHookLength_mm;
        set => SetAndRecalc(ref _d32StandardHookLength_mm, value);
    }

    public string Stirrup135HookName
    {
        get => _stirrup135HookName;
        set => SetField(ref _stirrup135HookName, value ?? string.Empty);
    }

    public string Standard135HookName
    {
        get => _standard135HookName;
        set => SetField(ref _standard135HookName, value ?? string.Empty);
    }

    public double H5_LegLength_mm
    {
        get => _h5_LegLength_mm;
        set => SetAndRecalc(ref _h5_LegLength_mm, value);
    }

    // Web Y Offsets & H7 Layer Zs
    public string WebYOffsetsText
    {
        get => _webYOffsetsText;
        set
        {
            string next = value ?? string.Empty;
            if (!SetField(ref _webYOffsetsText, next)) return;
            if (TryParseDoubleList(next, out List<double> parsed))
            {
                _webYOffsets_mm = parsed;
                RecalculatePlan();
            }
        }
    }

    public string H7LayerZsText
    {
        get => _h7LayerZsText;
        set
        {
            string next = value ?? string.Empty;
            if (!SetField(ref _h7LayerZsText, next)) return;
            if (TryParseDoubleList(next, out List<double> parsed))
            {
                _h7_LayerZs_mm = parsed;
                RecalculatePlan();
            }
        }
    }

    // Mark Quantities
    public int H1_1_Count
    {
        get => _h1_1_Count;
        set => SetAndRecalc(ref _h1_1_Count, value);
    }

    public int H1a_PairsPerSide
    {
        get => _h1a_PairsPerSide;
        set => SetAndRecalc(ref _h1a_PairsPerSide, value);
    }

    public int H1_2b_CountPerSide
    {
        get => _h1_2b_CountPerSide;
        set => SetAndRecalc(ref _h1_2b_CountPerSide, value);
    }

    public int H1_2c_Count
    {
        get => _h1_2c_Count;
        set => SetAndRecalc(ref _h1_2c_Count, value);
    }

    public int H2_1_Count
    {
        get => _h2_1_Count;
        set => SetAndRecalc(ref _h2_1_Count, value);
    }

    public int H2_2_Count
    {
        get => _h2_2_Count;
        set => SetAndRecalc(ref _h2_2_Count, value);
    }

    public int H3_Count
    {
        get => _h3_Count;
        set => SetAndRecalc(ref _h3_Count, value);
    }

    public int H4_1_LevelsPerSide
    {
        get => _h4_1_LevelsPerSide;
        set => SetAndRecalc(ref _h4_1_LevelsPerSide, value);
    }

    public int H4_2_LevelsPerSide
    {
        get => _h4_2_LevelsPerSide;
        set => SetAndRecalc(ref _h4_2_LevelsPerSide, value);
    }

    public int H4a_1_LevelsPerWeb
    {
        get => _h4a_1_LevelsPerWeb;
        set => SetAndRecalc(ref _h4a_1_LevelsPerWeb, value);
    }

    public int H4a_2_LevelsPerWeb
    {
        get => _h4a_2_LevelsPerWeb;
        set => SetAndRecalc(ref _h4a_2_LevelsPerWeb, value);
    }

    public int H5a_LevelsPerSide
    {
        get => _h5a_LevelsPerSide;
        set => SetAndRecalc(ref _h5a_LevelsPerSide, value);
    }

    public int H5b_LevelsPerSide
    {
        get => _h5b_LevelsPerSide;
        set => SetAndRecalc(ref _h5b_LevelsPerSide, value);
    }

    public int H6_1_CountPerWebPerSide
    {
        get => _h6_1_CountPerWebPerSide;
        set => SetAndRecalc(ref _h6_1_CountPerWebPerSide, value);
    }

    public int H6_2_CountPerWeb
    {
        get => _h6_2_CountPerWeb;
        set => SetAndRecalc(ref _h6_2_CountPerWeb, value);
    }

    public bool H6_1a_Enabled
    {
        get => _h6_1a_Enabled;
        set => SetAndRecalc(ref _h6_1a_Enabled, value);
    }

    public int H7_CountPerLayer
    {
        get => _h7_CountPerLayer;
        set => SetAndRecalc(ref _h7_CountPerLayer, value);
    }

    // Batch CSV properties
    public string? BatchCsvPath
    {
        get => _batchCsvPath;
        private set
        {
            if (SetField(ref _batchCsvPath, value))
                OnPropertyChanged(nameof(HasBatchCsv));
        }
    }

    public bool HasBatchCsv => !string.IsNullOrWhiteSpace(BatchCsvPath);

    public string BatchCsvStatusText
    {
        get => _batchCsvStatusText;
        private set => SetField(ref _batchCsvStatusText, value);
    }

    // Live KPI outputs
    public PierheadPlan? CurrentPlan
    {
        get => _currentPlan;
        private set => SetField(ref _currentPlan, value);
    }

    public int TotalSets
    {
        get => _totalSets;
        private set => SetField(ref _totalSets, value);
    }

    public int VaryingSets
    {
        get => _varyingSets;
        private set => SetField(ref _varyingSets, value);
    }

    public int TotalBars
    {
        get => _totalBars;
        private set => SetField(ref _totalBars, value);
    }

    public double EstimatedD19Kg
    {
        get => _estimatedD19Kg;
        private set
        {
            if (SetField(ref _estimatedD19Kg, value))
                OnPropertyChanged(nameof(EstimatedD19KgText));
        }
    }

    public double EstimatedD32Kg
    {
        get => _estimatedD32Kg;
        private set
        {
            if (SetField(ref _estimatedD32Kg, value))
                OnPropertyChanged(nameof(EstimatedD32KgText));
        }
    }

    public double EstimatedTotalKg
    {
        get => _estimatedTotalKg;
        private set
        {
            if (SetField(ref _estimatedTotalKg, value))
                OnPropertyChanged(nameof(EstimatedTotalKgText));
        }
    }

    public double MinClearCoverMm
    {
        get => _minClearCoverMm;
        private set
        {
            if (SetField(ref _minClearCoverMm, value))
                OnPropertyChanged(nameof(MinClearCoverText));
        }
    }

    public int CoverViolationCount
    {
        get => _coverViolationCount;
        private set => SetField(ref _coverViolationCount, value);
    }

    public bool IsCoverPassing
    {
        get => _isCoverPassing;
        private set => SetField(ref _isCoverPassing, value);
    }

    public string StatusBadgeText
    {
        get => _statusBadgeText;
        private set => SetField(ref _statusBadgeText, value);
    }

    public string EstimatedD19KgText => $"{EstimatedD19Kg.ToString("N1", IdCulture)} kg";
    public string EstimatedD32KgText => $"{EstimatedD32Kg.ToString("N1", IdCulture)} kg";
    public string EstimatedTotalKgText => $"{EstimatedTotalKg.ToString("N1", IdCulture)} kg";
    public string MinClearCoverText => $"{MinClearCoverMm.ToString("N1", IdCulture)} mm";

    public string WarningsText
    {
        get => _warningsText;
        private set => SetField(ref _warningsText, value);
    }

    public bool HasWarnings
    {
        get => _hasWarnings;
        private set => SetField(ref _hasWarnings, value);
    }

    public PierheadRebarConfig BuildFinalConfig()
    {
        PierheadRebarConfig cfg = _workingConfig.Clone();
        cfg.PresetName = string.IsNullOrWhiteSpace(PresetName) ? "HBR2-Pierhead-P147S" : PresetName.Trim();
        cfg.PartitionPrefix = PartitionPrefix;
        cfg.Create3DColorFilters = Create3DColorFilters;
        cfg.EnableCanHostRebarAutoFix = EnableCanHostRebarAutoFix;
        cfg.Cover_mm = Cover_mm;
        cfg.Spacing_mm = Spacing_mm;
        cfg.D19_mm = D19_mm;
        cfg.D32_mm = D32_mm;
        cfg.D19SeismicHookLength_mm = D19SeismicHookLength_mm;
        cfg.D32StandardHookLength_mm = D32StandardHookLength_mm;
        cfg.Stirrup135HookName = Stirrup135HookName;
        cfg.Standard135HookName = Standard135HookName;
        cfg.H5_LegLength_mm = H5_LegLength_mm;

        cfg.H1_1_Count = H1_1_Count;
        cfg.H1a_PairsPerSide = H1a_PairsPerSide;
        cfg.H1_2b_CountPerSide = H1_2b_CountPerSide;
        cfg.H1_2c_Count = H1_2c_Count;
        cfg.H2_1_Count = H2_1_Count;
        cfg.H2_2_Count = H2_2_Count;
        cfg.H3_Count = H3_Count;
        cfg.H4_1_LevelsPerSide = H4_1_LevelsPerSide;
        cfg.H4_2_LevelsPerSide = H4_2_LevelsPerSide;
        cfg.H4a_1_LevelsPerWeb = H4a_1_LevelsPerWeb;
        cfg.H4a_2_LevelsPerWeb = H4a_2_LevelsPerWeb;
        cfg.H5a_LevelsPerSide = H5a_LevelsPerSide;
        cfg.H5b_LevelsPerSide = H5b_LevelsPerSide;
        cfg.H6_1_CountPerWebPerSide = H6_1_CountPerWebPerSide;
        cfg.H6_2_CountPerWeb = H6_2_CountPerWeb;
        cfg.H6_1a_Enabled = H6_1a_Enabled;
        cfg.H7_CountPerLayer = H7_CountPerLayer;

        cfg.WebYOffsets_mm = _webYOffsets_mm.Count > 0
            ? new List<double>(_webYOffsets_mm)
            : new List<double> { -1550.0, -517.0, 517.0, 1550.0 };
        cfg.H7_LayerZs_mm = _h7_LayerZs_mm.Count > 0
            ? new List<double>(_h7_LayerZs_mm)
            : new List<double> { 2150.0, 1620.0 };

        if (MarkConfigItems.Count > 0)
        {
            var syncedMarks = new Dictionary<string, PierheadMarkConfig>(StringComparer.OrdinalIgnoreCase);
            foreach (PierheadMarkConfigItem item in MarkConfigItems)
                syncedMarks[item.Mark] = item.ToModel();
            cfg.MarkConfigs = syncedMarks;
        }

        _workingConfig = cfg.Clone();
        return cfg;
    }

    public void ApplyConfig(PierheadRebarConfig source)
    {
        PierheadRebarConfig cfg = (source ?? PierheadRebarConfig.CreateHbr2P147SDefault()).Clone();
        _workingConfig = cfg.Clone();
        _isLoading = true;
        try
        {
            PresetName = cfg.PresetName;
            if (PresetNames.Contains(cfg.PresetName))
                SelectedPresetName = cfg.PresetName;

            Cover_mm = cfg.Cover_mm;
            Spacing_mm = cfg.Spacing_mm;
            PartitionPrefix = cfg.PartitionPrefix;
            Create3DColorFilters = cfg.Create3DColorFilters;
            EnableCanHostRebarAutoFix = cfg.EnableCanHostRebarAutoFix;

            D19_mm = cfg.D19_mm;
            D32_mm = cfg.D32_mm;
            D19SeismicHookLength_mm = cfg.D19SeismicHookLength_mm;
            D32StandardHookLength_mm = cfg.D32StandardHookLength_mm;
            Stirrup135HookName = cfg.Stirrup135HookName;
            Standard135HookName = cfg.Standard135HookName;
            H5_LegLength_mm = cfg.H5_LegLength_mm;

            H1_1_Count = cfg.H1_1_Count;
            H1a_PairsPerSide = cfg.H1a_PairsPerSide;
            H1_2b_CountPerSide = cfg.H1_2b_CountPerSide;
            H1_2c_Count = cfg.H1_2c_Count;
            H2_1_Count = cfg.H2_1_Count;
            H2_2_Count = cfg.H2_2_Count;
            H3_Count = cfg.H3_Count;
            H4_1_LevelsPerSide = cfg.H4_1_LevelsPerSide;
            H4_2_LevelsPerSide = cfg.H4_2_LevelsPerSide;
            H4a_1_LevelsPerWeb = cfg.H4a_1_LevelsPerWeb;
            H4a_2_LevelsPerWeb = cfg.H4a_2_LevelsPerWeb;
            H5a_LevelsPerSide = cfg.H5a_LevelsPerSide;
            H5b_LevelsPerSide = cfg.H5b_LevelsPerSide;
            H6_1_CountPerWebPerSide = cfg.H6_1_CountPerWebPerSide;
            H6_2_CountPerWeb = cfg.H6_2_CountPerWeb;
            H6_1a_Enabled = cfg.H6_1a_Enabled;
            H7_CountPerLayer = cfg.H7_CountPerLayer;

            _webYOffsets_mm = cfg.WebYOffsets_mm is { Count: > 0 }
                ? new List<double>(cfg.WebYOffsets_mm)
                : new List<double> { -1550.0, -517.0, 517.0, 1550.0 };
            _h7_LayerZs_mm = cfg.H7_LayerZs_mm is { Count: > 0 }
                ? new List<double>(cfg.H7_LayerZs_mm)
                : new List<double> { 2150.0, 1620.0 };

            WebYOffsetsText = FormatDoubleList(_webYOffsets_mm);
            H7LayerZsText = FormatDoubleList(_h7_LayerZs_mm);

            LoadMarkConfigItems(cfg.MarkConfigs);
        }
        finally
        {
            _isLoading = false;
        }

        NotifyHostChanged();
        RecalculatePlan();
    }

    public void LoadPreset()
    {
        if (string.IsNullOrWhiteSpace(SelectedPresetName)) return;
        try
        {
            PierheadRebarConfig loaded = _presetService.LoadPreset(SelectedPresetName);
            ApplyConfig(loaded);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Gagal memuat preset: {ex.Message}", "Preset Error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    public void SavePreset()
    {
        if (string.IsNullOrWhiteSpace(PresetName)) return;
        try
        {
            PierheadRebarConfig cfg = BuildFinalConfig();
            _presetService.SavePreset(cfg);
            RefreshPresetList();
            SelectedPresetName = cfg.PresetName;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Gagal menyimpan preset: {ex.Message}", "Preset Error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    public void DeletePreset()
    {
        if (string.IsNullOrWhiteSpace(SelectedPresetName)) return;
        string targetName = SelectedPresetName.Trim();
        if (targetName.Equals("HBR2-Pierhead-P147S", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show("Preset default HBR2-Pierhead-P147S tidak dapat dihapus.", "Delete Preset", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            string filePath = Path.Combine(_presetService.PresetsDirectory, $"{SanitizeFileName(targetName)}.json");
            if (File.Exists(filePath))
                File.Delete(filePath);

            RefreshPresetList();
            SelectedPresetName = PresetNames.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(SelectedPresetName))
                LoadPreset();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Gagal menghapus preset: {ex.Message}", "Delete Preset Error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    public void ResetDefault()
    {
        ApplyConfig(PierheadRebarConfig.CreateHbr2P147SDefault());
    }

    private void ExportPreset()
    {
        try
        {
            var dlg = new SaveFileDialog
            {
                Title = "Ekspor Konfigurasi Pierhead (JSON)",
                Filter = "JSON Files (*.json)|*.json|All Files (*.*)|*.*",
                FileName = $"{(string.IsNullOrWhiteSpace(PresetName) ? "PierheadConfig" : PresetName.Trim())}.json"
            };
            if (dlg.ShowDialog() == true)
            {
                PierheadRebarConfig cfg = BuildFinalConfig();
                _presetService.ExportToFile(cfg, dlg.FileName);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Gagal mengekspor preset: {ex.Message}", "Export Error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ImportPreset()
    {
        try
        {
            var dlg = new OpenFileDialog
            {
                Title = "Impor Konfigurasi Pierhead (JSON)",
                Filter = "JSON Files (*.json)|*.json|All Files (*.*)|*.*"
            };
            if (dlg.ShowDialog() == true)
            {
                PierheadRebarConfig loaded = _presetService.ImportFromFile(dlg.FileName);
                ApplyConfig(loaded);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Gagal mengimpor preset: {ex.Message}", "Import Error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void LoadBatchCsv()
    {
        try
        {
            var dlg = new OpenFileDialog
            {
                Title = "Load Batch Manifest CSV (400+ Piers)",
                Filter = "CSV Files (*.csv)|*.csv|All Files (*.*)|*.*"
            };
            if (dlg.ShowDialog() == true)
            {
                List<PierheadBatchEntry> entries = PierheadPresetService.LoadBatchCsv(dlg.FileName);
                BatchCsvPath = dlg.FileName;
                BatchCsvStatusText = $"{entries.Count} pier siap ({Path.GetFileName(dlg.FileName)})";
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Gagal membaca Batch CSV: {ex.Message}", "Batch CSV Error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void GenerateSampleBatchCsv()
    {
        try
        {
            var dlg = new SaveFileDialog
            {
                Title = "Generate Sample Batch CSV (400 Piers)",
                Filter = "CSV Files (*.csv)|*.csv|All Files (*.*)|*.*",
                FileName = "pierhead-batch-400.csv"
            };
            if (dlg.ShowDialog() == true)
            {
                PierheadPresetService.WriteSampleBatchCsv(dlg.FileName, 400);
                BatchCsvPath = dlg.FileName;
                BatchCsvStatusText = $"Contoh CSV 400 pier dibuat ({Path.GetFileName(dlg.FileName)})";
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Gagal membuat Sample Batch CSV: {ex.Message}", "Batch CSV Error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void RefreshPresetList()
    {
        try
        {
            _presetService.EnsureDefaultPreset();
            IReadOnlyList<string> names = _presetService.ListPresetNames();
            PresetNames.Clear();
            foreach (string name in names)
                PresetNames.Add(name);
        }
        catch
        {
            // Keep UI functional even if AppData preset folder is unavailable.
        }
    }

    private void EnableAllMarks()
    {
        _isLoading = true;
        try
        {
            foreach (PierheadMarkConfigItem item in MarkConfigItems)
                item.Enabled = true;
        }
        finally
        {
            _isLoading = false;
        }
        RecalculatePlan();
    }

    private void ResetMarkConfigs()
    {
        _isLoading = true;
        try
        {
            LoadMarkConfigItems(PierheadRebarConfig.CreateDefaultMarkConfigs());
        }
        finally
        {
            _isLoading = false;
        }
        RecalculatePlan();
    }

    private void LoadMarkConfigItems(Dictionary<string, PierheadMarkConfig>? markConfigs)
    {
        Dictionary<string, PierheadMarkConfig> defaults = PierheadRebarConfig.CreateDefaultMarkConfigs();
        Dictionary<string, PierheadMarkConfig> source = markConfigs is { Count: > 0 } ? markConfigs : defaults;

        MarkConfigItems.Clear();
        foreach (KeyValuePair<string, PierheadMarkConfig> def in defaults)
        {
            PierheadMarkConfig cfg = source.TryGetValue(def.Key, out PierheadMarkConfig? existing)
                ? existing.Clone()
                : def.Value.Clone();
            if (string.IsNullOrWhiteSpace(cfg.Mark))
                cfg.Mark = def.Key;

            MarkConfigItems.Add(new PierheadMarkConfigItem(cfg, OnMarkConfigItemChanged));
        }
    }

    private void OnMarkConfigItemChanged()
    {
        RecalculatePlan();
    }

    private static bool TryParseDoubleList(string text, out List<double> values)
    {
        values = new List<double>();
        if (string.IsNullOrWhiteSpace(text))
            return false;

        string[] parts = text.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (string part in parts)
        {
            if (!double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
                return false;
            values.Add(v);
        }

        return values.Count > 0;
    }

    private static string FormatDoubleList(IEnumerable<double> values)
        => string.Join(", ", values.Select(v => v.ToString("0.###", CultureInfo.InvariantCulture)));

    private void NotifyHostChanged()
    {
        OnPropertyChanged(nameof(HostCountText));
        OnPropertyChanged(nameof(HostDimensionsText));
        OnPropertyChanged(nameof(ActiveHostXSummaryText));
        OnPropertyChanged(nameof(ActiveHostYSummaryText));
        OnPropertyChanged(nameof(ActiveHostHeightSummaryText));
        OnPropertyChanged(nameof(ActiveHostPierTagText));
    }

    private void RecalculatePlan()
    {
        if (_isLoading) return;

        try
        {
            PierheadRebarConfig config = BuildFinalConfig();
            PierheadPlan plan = PierheadLayoutCalculator.Calculate(PrimaryGeometry, config);
            CurrentPlan = plan;

            TotalSets = plan.TotalSets;
            VaryingSets = plan.VaryingSets;
            TotalBars = plan.TotalBars;
            EstimatedD19Kg = plan.EstimatedD19Kg;
            EstimatedD32Kg = plan.EstimatedD32Kg;
            EstimatedTotalKg = plan.EstimatedTotalKg;
            MinClearCoverMm = plan.MinClearCoverMm;
            CoverViolationCount = plan.CoverViolationCount;

            IsCoverPassing = plan.CoverViolationCount == 0 && plan.MinClearCoverMm >= config.Cover_mm - 0.1;
            StatusBadgeText = IsCoverPassing
                ? $"PASS ({plan.MinClearCoverMm.ToString("N1", IdCulture)} mm)"
                : $"CHECK ({plan.CoverViolationCount} violations)";

            MarkBreakdowns.Clear();
            foreach (PierheadMarkSummary m in plan.MarkSummaries)
            {
                MarkBreakdowns.Add(new PierheadMarkBreakdownRow
                {
                    Mark = m.Mark,
                    DiameterDisplay = $"D{m.Diameter_mm:0}",
                    Sets = m.Sets,
                    Bars = m.Bars,
                    BarsDisplay = m.Bars.ToString("N0", IdCulture),
                    LengthRangeDisplay = Math.Abs(m.MaxLengthMm - m.MinLengthMm) < 1.0
                        ? $"{m.MinLengthMm.ToString("N0", IdCulture)}"
                        : $"{m.MinLengthMm.ToString("N0", IdCulture)}–{m.MaxLengthMm.ToString("N0", IdCulture)}",
                    WeightKgDisplay = m.TotalKg.ToString("N1", IdCulture)
                });
            }

            Warnings.Clear();
            foreach (string w in plan.Warnings)
                Warnings.Add(w);
            HasWarnings = Warnings.Count > 0;
            WarningsText = HasWarnings ? string.Join(Environment.NewLine, Warnings) : string.Empty;
        }
        catch (Exception ex)
        {
            IsCoverPassing = false;
            StatusBadgeText = "INVALID";
            Warnings.Clear();
            Warnings.Add($"Parameter tidak valid: {ex.Message}");
            HasWarnings = true;
            WarningsText = $"Parameter tidak valid: {ex.Message}";
        }
    }

    private static string SanitizeFileName(string name)
    {
        string sanitized = name;
        foreach (char c in Path.GetInvalidFileNameChars())
            sanitized = sanitized.Replace(c, '_');
        return sanitized;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void SetAndRecalc<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (SetField(ref field, value, propertyName))
            RecalculatePlan();
    }
}
