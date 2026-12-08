using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using BoredpileRebarBuilder.Core;
using BoredpileRebarBuilder.Models;
using BoredpileRebarBuilder.Services;
using Microsoft.Win32;

namespace BoredpileRebarBuilder.UI;

public sealed class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    public RelayCommand(Action execute, Func<bool>? canExecute = null)
        : this(_ => execute(), canExecute is null ? null : _ => canExecute())
    {
    }

    public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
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

public sealed class LongitudinalSegmentViewModel : INotifyPropertyChanged
{
    private readonly Action? _onChanged;
    private int _segmentIndex;
    private string _barTypeName = "B1";
    private double _length_mm = 12000.0;
    private double _oddBarLength_mm;
    private bool _applyTangentialShift;
    private bool _placeSpliceSpiralAtStart;

    public LongitudinalSegmentViewModel(Action? onChanged = null)
    {
        _onChanged = onChanged;
    }

    public LongitudinalSegmentViewModel(LongitudinalSegmentSpec spec, Action? onChanged = null)
        : this(onChanged)
    {
        _segmentIndex = spec.SegmentIndex;
        _barTypeName = spec.BarTypeName;
        _length_mm = spec.Length_mm;
        _oddBarLength_mm = spec.OddBarLength_mm;
        _applyTangentialShift = spec.ApplyTangentialShift;
        _placeSpliceSpiralAtStart = spec.PlaceSpliceSpiralAtStart;
    }

    public int SegmentIndex
    {
        get => _segmentIndex;
        set { if (SetField(ref _segmentIndex, value)) _onChanged?.Invoke(); }
    }

    public string BarTypeName
    {
        get => _barTypeName;
        set { if (SetField(ref _barTypeName, value ?? string.Empty)) _onChanged?.Invoke(); }
    }

    public double Length_mm
    {
        get => _length_mm;
        set { if (SetField(ref _length_mm, value)) _onChanged?.Invoke(); }
    }

    public double OddBarLength_mm
    {
        get => _oddBarLength_mm;
        set { if (SetField(ref _oddBarLength_mm, value)) _onChanged?.Invoke(); }
    }

    public bool ApplyTangentialShift
    {
        get => _applyTangentialShift;
        set { if (SetField(ref _applyTangentialShift, value)) _onChanged?.Invoke(); }
    }

    public bool PlaceSpliceSpiralAtStart
    {
        get => _placeSpliceSpiralAtStart;
        set { if (SetField(ref _placeSpliceSpiralAtStart, value)) _onChanged?.Invoke(); }
    }

    public LongitudinalSegmentSpec ToSpec() => new()
    {
        SegmentIndex = SegmentIndex,
        BarTypeName = BarTypeName,
        Length_mm = Length_mm,
        OddBarLength_mm = OddBarLength_mm,
        ApplyTangentialShift = ApplyTangentialShift,
        PlaceSpliceSpiralAtStart = PlaceSpliceSpiralAtStart
    };

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
}

public sealed class SpiralZoneViewModel : INotifyPropertyChanged
{
    private readonly Action? _onChanged;
    private string _zoneName = "Zona";
    private string _barTypeName = "B2";
    private double _barDiameter_mm = 15.9;
    private double _height_mm = 5000.0;
    private double _pitch_mm = 200.0;
    private int _baseFinishingTurns;
    private int _topFinishingTurns;

    public SpiralZoneViewModel(Action? onChanged = null)
    {
        _onChanged = onChanged;
    }

    public SpiralZoneViewModel(SpiralZoneSpec spec, Action? onChanged = null)
        : this(onChanged)
    {
        _zoneName = spec.ZoneName;
        _barTypeName = spec.BarTypeName;
        _barDiameter_mm = spec.BarDiameter_mm;
        _height_mm = spec.Height_mm;
        _pitch_mm = spec.Pitch_mm;
        _baseFinishingTurns = spec.BaseFinishingTurns;
        _topFinishingTurns = spec.TopFinishingTurns;
    }

    public string ZoneName
    {
        get => _zoneName;
        set { if (SetField(ref _zoneName, value ?? string.Empty)) _onChanged?.Invoke(); }
    }

    public string BarTypeName
    {
        get => _barTypeName;
        set { if (SetField(ref _barTypeName, value ?? string.Empty)) _onChanged?.Invoke(); }
    }

    public double BarDiameter_mm
    {
        get => _barDiameter_mm;
        set { if (SetField(ref _barDiameter_mm, value)) _onChanged?.Invoke(); }
    }

    public double Height_mm
    {
        get => _height_mm;
        set { if (SetField(ref _height_mm, value)) _onChanged?.Invoke(); }
    }

    public double Pitch_mm
    {
        get => _pitch_mm;
        set { if (SetField(ref _pitch_mm, value)) _onChanged?.Invoke(); }
    }

    public int BaseFinishingTurns
    {
        get => _baseFinishingTurns;
        set { if (SetField(ref _baseFinishingTurns, value)) _onChanged?.Invoke(); }
    }

    public int TopFinishingTurns
    {
        get => _topFinishingTurns;
        set { if (SetField(ref _topFinishingTurns, value)) _onChanged?.Invoke(); }
    }

    public SpiralZoneSpec ToSpec() => new()
    {
        ZoneName = ZoneName,
        BarTypeName = BarTypeName,
        BarDiameter_mm = BarDiameter_mm,
        Height_mm = Height_mm,
        Pitch_mm = Pitch_mm,
        BaseFinishingTurns = BaseFinishingTurns,
        TopFinishingTurns = TopFinishingTurns
    };

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
}

public sealed class BuilderViewModel : INotifyPropertyChanged
{
    private readonly PresetService _presetService = new();
    private bool _isLoading;

    private PileGeometryInfo _selectedPreviewPile;
    private string? _selectedPresetName;

    // Tab 1: Host & Umum
    private bool _useHostCoverParameters = true;
    private double _coverSideOverride_mm = 75.0;
    private double _coverBotOverride_mm = 75.0;
    private double _protrusionAboveTop_mm = 1600.0;
    private string _spiralShapeName = "M_SP";
    private bool _autoTransferMissingStandards = true;
    private string _standardTemplateRvtPath =
        @"D:\HARBOUR ROAD 2\DATA BIM\LOD 350\Tulangan Selatan\Struktur Dimensi P147.S Tulangan TPLT 2.rvt";

    // Tab 2: Tulangan Utama
    private int _barCount = 16;
    private double _startAngle_deg;
    private double _barDiameter_mm = 32.3;
    private double _spliceShiftDiameter_mm = 32.0;
    private double _spiralAllowance_mm = 16.0;
    private double _lapLength_mm = 1600.0;
    private double _maxStockLength_mm = 12000.0;
    private string _mainShapeName = "M_00";
    private string _bottomBarTypeName = "B1a";
    private string _topBarTypeName = "B1";
    private double _bottomTypeZoneHeight_mm = 19000.0;
    private bool _enableTopStagger50Percent = true;
    private LongitudinalSegmentationMode _segmentationMode = LongitudinalSegmentationMode.CustomSchedule;
    private LongitudinalSegmentViewModel? _selectedCustomSegment;

    // Tab 3: Spiral Utama
    private SpiralZoneViewModel? _selectedSpiralZone;

    // Tab 4: Splice, Ring & B5
    private bool _spliceSpiralEnabled = true;
    private string _spliceSpiralBarType = "B2d";
    private double _spliceSpiralBarDiameter_mm = 15.9;
    private string _spliceSpiralShapeName = "M_SP";
    private double _spliceSpiralHeight_mm = 750.0;
    private double _spliceSpiralPitch_mm = 250.0;

    private bool _stiffenerEnabled = true;
    private string _stiffenerBarType = "B3";
    private double _stiffenerBarDiameter_mm = 15.9;
    private string _stiffenerShapeName = "M_T3";
    private double _stiffenerOverlapA_mm = 1283.0;
    private double _stiffenerSpacing_mm = 3000.0;
    private double _stiffenerBottomOffset_mm = 1938.0;
    private double _stiffenerTopOffset_mm = 48.0;

    private bool _topDowelEnabled = true;
    private string _topDowelBarType = "B5";
    private double _topDowelBarDiameter_mm = 19.1;
    private string _topDowelShapeName = "M_T10";
    private string _topDowelHookType = "Standard - 180 deg.";
    private bool _topDowelHookPointsInward = true;
    private double _topDowelHeight_mm = 2100.0;
    private double _topDowelStartOffset_mm;
    private TopDowelPlacementMode _topDowelPlacementMode = TopDowelPlacementMode.AdjacentToMainBar;
    private double _topDowelExtraClearance_mm;

    // Tab 5: PDA Test
    private bool _pdaEnabled;
    private bool _pdaExtraMainBarsEnabled = true;
    private string _pdaExtraMainBarType = "B1b";
    private double _pdaExtraMainBarDiameter_mm = 32.3;
    private string _pdaExtraMainBarShape = "M_00";
    private double _pdaExtraMainBarLength_mm = 2900.0;
    private double _pdaExtraMainBarTopAbove_mm = 1850.0;

    private bool _pdaHeadSpiralEnabled = true;
    private string _pdaHeadSpiralBarType = "B2c";
    private double _pdaHeadSpiralBarDiameter_mm = 15.9;
    private string _pdaHeadSpiralShape = "M_SP";
    private double _pdaHeadSpiralHeight_mm = 2975.0;
    private double _pdaHeadSpiralPitch_mm = 250.0;
    private double _pdaHeadSpiralTopAbove_mm = 1850.0;

    private double _pdaMainStiffenerTopExtension_mm = 1000.0;
    private bool _pdaHeadStiffenerEnabled = true;
    private string _pdaHeadStiffenerBarType = "B3";
    private string _pdaHeadStiffenerShape = "M_T3";
    private int _pdaHeadStiffenerCount = 3;
    private double _pdaHeadStiffenerSpacing_mm = 50.0;
    private double _pdaHeadStiffenerTopAbove_mm = 1824.0;

    private bool _pdaHeadMeshEnabled = true;
    private string _pdaHeadMeshBarType = "B6";
    private double _pdaHeadMeshBarDiameter_mm = 19.1;
    private string _pdaHeadMeshShape = "M_02";
    private string _pdaHeadMeshHookType = "Standard - 90 deg.";
    private double _pdaHeadMeshSpacing_mm = 150.0;
    private double _pdaHeadMeshArraySpan_mm = 1500.0;
    private double _pdaHeadMeshTopAbove_mm = 1850.0;
    private double _pdaHeadMeshLayerStep_mm = 15.9;

    // Tab 6: Naming & Visibilitas
    private string _presetName = "HBR2-Dia1800-P147S";
    private string _commentTagPrefix = "BPBuilder:";
    private string _scheduleMark = "1";
    private bool _setPartitionFromHostName;
    private bool _setUnobscuredInActive3D = true;
    private bool _replaceExistingBuilderBars = true;
    private bool _create3DColorFilters = true;

    // Preview & Summary
    private CagePlan? _currentPlan;
    private string _summaryText = string.Empty;
    private string _totalSetsText = "0 set";
    private string _totalBarsText = "0 batang";
    private string _estimatedMassText = "0.0 kg";
    private string _breakdownByTypeText = "-";
    private bool _hasWarnings;

    public BuilderViewModel(
        IReadOnlyList<PileGeometryInfo> piles,
        DocumentRebarCatalog catalog,
        RebarConfig initialConfig)
    {
        SelectedPiles = new ObservableCollection<PileGeometryInfo>(
            piles is { Count: > 0 } ? piles : new[] { new PileGeometryInfo { HostName = "Sample-Pile" } });
        _selectedPreviewPile = SelectedPiles[0];

        Catalog = catalog ?? DocumentRebarCatalog.CreateDefaultSample();
        PresetNames = new ObservableCollection<string>();
        CustomSegments = new ObservableCollection<LongitudinalSegmentViewModel>();
        SpiralZones = new ObservableCollection<SpiralZoneViewModel>();
        Warnings = new ObservableCollection<string>();
        MarkConfigItems = new ObservableCollection<MarkConfigItemViewModel>();

        LoadPresetCommand = new RelayCommand(ExecuteLoadPreset, () => !string.IsNullOrWhiteSpace(SelectedPresetName));
        SavePresetCommand = new RelayCommand(ExecuteSavePreset, () => !string.IsNullOrWhiteSpace(PresetName));
        ResetDefaultCommand = new RelayCommand(ExecuteResetDefault);
        LoadPdaDefaultCommand = new RelayCommand(ExecuteLoadPdaDefault);
        ImportPresetCommand = new RelayCommand(ExecuteImportPreset);
        ExportPresetCommand = new RelayCommand(ExecuteExportPreset);
        BrowseTemplateRvtCommand = new RelayCommand(ExecuteBrowseTemplateRvt);

        AddSegmentCommand = new RelayCommand(ExecuteAddSegment);
        RemoveSegmentCommand = new RelayCommand(ExecuteRemoveSegment, () => SelectedCustomSegment is not null);
        AddSpiralZoneCommand = new RelayCommand(ExecuteAddSpiralZone);
        RemoveSpiralZoneCommand = new RelayCommand(ExecuteRemoveSpiralZone, () => SelectedSpiralZone is not null && SpiralZones.Count > 1);
        EnableAllMarksCommand = new RelayCommand(() => { foreach (var m in MarkConfigItems) m.Enabled = true; });
        ResetMarkConfigsCommand = new RelayCommand(() =>
        {
            MarkConfigItemViewModel.LoadInto(MarkConfigItems, null, RebarConfig.CreateDefaultMarkConfigs(), RecalculatePlan);
            RecalculatePlan();
        });

        RefreshPresetList();
        ApplyConfig(initialConfig ?? RebarConfig.CreateHbr2Dia1800Default());
    }

    public ObservableCollection<PileGeometryInfo> SelectedPiles { get; }
    public DocumentRebarCatalog Catalog { get; }
    public ObservableCollection<string> PresetNames { get; }
    public ObservableCollection<LongitudinalSegmentViewModel> CustomSegments { get; }
    public ObservableCollection<SpiralZoneViewModel> SpiralZones { get; }
    public ObservableCollection<string> Warnings { get; }
    public ObservableCollection<MarkConfigItemViewModel> MarkConfigItems { get; }

    public IReadOnlyList<LongitudinalSegmentationMode> SegmentationModes { get; } =
        Enum.GetValues<LongitudinalSegmentationMode>();

    public IReadOnlyList<TopDowelPlacementMode> TopDowelPlacementModes { get; } =
        Enum.GetValues<TopDowelPlacementMode>();

    public ICommand LoadPresetCommand { get; }
    public ICommand SavePresetCommand { get; }
    public ICommand ResetDefaultCommand { get; }
    public ICommand LoadPdaDefaultCommand { get; }
    public ICommand ImportPresetCommand { get; }
    public ICommand ExportPresetCommand { get; }
    public ICommand BrowseTemplateRvtCommand { get; }
    public ICommand AddSegmentCommand { get; }
    public ICommand RemoveSegmentCommand { get; }
    public ICommand AddSpiralZoneCommand { get; }
    public ICommand RemoveSpiralZoneCommand { get; }
    public ICommand EnableAllMarksCommand { get; }
    public ICommand ResetMarkConfigsCommand { get; }

    public string PileCountText => $"{SelectedPiles.Count} tiang terpilih";
    public bool HasMultiplePiles => SelectedPiles.Count > 1;
    public bool IsCustomScheduleMode => SegmentationMode == LongitudinalSegmentationMode.CustomSchedule;
    public bool IsCoverOverrideEnabled => !UseHostCoverParameters;

    public PileGeometryInfo SelectedPreviewPile
    {
        get => _selectedPreviewPile;
        set
        {
            if (value is null) return;
            if (SetField(ref _selectedPreviewPile, value))
                RecalculatePlan();
        }
    }

    public string? SelectedPresetName
    {
        get => _selectedPresetName;
        set
        {
            if (SetField(ref _selectedPresetName, value))
                RelayCommand.RaiseCanExecuteChanged();
        }
    }

    #region Tab 1: Host & Umum
    public bool UseHostCoverParameters
    {
        get => _useHostCoverParameters;
        set
        {
            if (SetField(ref _useHostCoverParameters, value))
            {
                OnPropertyChanged(nameof(IsCoverOverrideEnabled));
                RecalculatePlan();
            }
        }
    }

    public double CoverSideOverride_mm
    {
        get => _coverSideOverride_mm;
        set => SetAndRecalc(ref _coverSideOverride_mm, value);
    }

    public double CoverBotOverride_mm
    {
        get => _coverBotOverride_mm;
        set => SetAndRecalc(ref _coverBotOverride_mm, value);
    }

    public double ProtrusionAboveTop_mm
    {
        get => _protrusionAboveTop_mm;
        set => SetAndRecalc(ref _protrusionAboveTop_mm, value);
    }

    public string SpiralShapeName
    {
        get => _spiralShapeName;
        set => SetAndRecalc(ref _spiralShapeName, value ?? string.Empty);
    }

    public bool AutoTransferMissingStandards
    {
        get => _autoTransferMissingStandards;
        set => SetField(ref _autoTransferMissingStandards, value);
    }

    public string StandardTemplateRvtPath
    {
        get => _standardTemplateRvtPath;
        set => SetField(ref _standardTemplateRvtPath, value ?? string.Empty);
    }
    #endregion

    #region Tab 2: Tulangan Utama
    public int BarCount
    {
        get => _barCount;
        set => SetAndRecalc(ref _barCount, value);
    }

    public double StartAngle_deg
    {
        get => _startAngle_deg;
        set => SetAndRecalc(ref _startAngle_deg, value);
    }

    public double BarDiameter_mm
    {
        get => _barDiameter_mm;
        set => SetAndRecalc(ref _barDiameter_mm, value);
    }

    public double SpliceShiftDiameter_mm
    {
        get => _spliceShiftDiameter_mm;
        set => SetAndRecalc(ref _spliceShiftDiameter_mm, value);
    }

    public double SpiralAllowance_mm
    {
        get => _spiralAllowance_mm;
        set => SetAndRecalc(ref _spiralAllowance_mm, value);
    }

    public double LapLength_mm
    {
        get => _lapLength_mm;
        set => SetAndRecalc(ref _lapLength_mm, value);
    }

    public double MaxStockLength_mm
    {
        get => _maxStockLength_mm;
        set => SetAndRecalc(ref _maxStockLength_mm, value);
    }

    public string MainShapeName
    {
        get => _mainShapeName;
        set => SetAndRecalc(ref _mainShapeName, value ?? string.Empty);
    }

    public string BottomBarTypeName
    {
        get => _bottomBarTypeName;
        set => SetAndRecalc(ref _bottomBarTypeName, value ?? string.Empty);
    }

    public string TopBarTypeName
    {
        get => _topBarTypeName;
        set => SetAndRecalc(ref _topBarTypeName, value ?? string.Empty);
    }

    public double BottomTypeZoneHeight_mm
    {
        get => _bottomTypeZoneHeight_mm;
        set => SetAndRecalc(ref _bottomTypeZoneHeight_mm, value);
    }

    public bool EnableTopStagger50Percent
    {
        get => _enableTopStagger50Percent;
        set => SetAndRecalc(ref _enableTopStagger50Percent, value);
    }

    public LongitudinalSegmentationMode SegmentationMode
    {
        get => _segmentationMode;
        set
        {
            if (SetField(ref _segmentationMode, value))
            {
                OnPropertyChanged(nameof(IsCustomScheduleMode));
                RecalculatePlan();
            }
        }
    }

    public LongitudinalSegmentViewModel? SelectedCustomSegment
    {
        get => _selectedCustomSegment;
        set
        {
            if (SetField(ref _selectedCustomSegment, value))
                RelayCommand.RaiseCanExecuteChanged();
        }
    }
    #endregion

    #region Tab 3: Spiral Utama
    public SpiralZoneViewModel? SelectedSpiralZone
    {
        get => _selectedSpiralZone;
        set
        {
            if (SetField(ref _selectedSpiralZone, value))
                RelayCommand.RaiseCanExecuteChanged();
        }
    }
    #endregion

    #region Tab 4: Splice, Ring & B5
    public bool SpliceSpiralEnabled
    {
        get => _spliceSpiralEnabled;
        set => SetAndRecalc(ref _spliceSpiralEnabled, value);
    }

    public string SpliceSpiralBarType
    {
        get => _spliceSpiralBarType;
        set => SetAndRecalc(ref _spliceSpiralBarType, value ?? string.Empty);
    }

    public double SpliceSpiralBarDiameter_mm
    {
        get => _spliceSpiralBarDiameter_mm;
        set => SetAndRecalc(ref _spliceSpiralBarDiameter_mm, value);
    }

    public string SpliceSpiralShapeName
    {
        get => _spliceSpiralShapeName;
        set => SetAndRecalc(ref _spliceSpiralShapeName, value ?? string.Empty);
    }

    public double SpliceSpiralHeight_mm
    {
        get => _spliceSpiralHeight_mm;
        set => SetAndRecalc(ref _spliceSpiralHeight_mm, value);
    }

    public double SpliceSpiralPitch_mm
    {
        get => _spliceSpiralPitch_mm;
        set => SetAndRecalc(ref _spliceSpiralPitch_mm, value);
    }

    public bool StiffenerEnabled
    {
        get => _stiffenerEnabled;
        set => SetAndRecalc(ref _stiffenerEnabled, value);
    }

    public string StiffenerBarType
    {
        get => _stiffenerBarType;
        set => SetAndRecalc(ref _stiffenerBarType, value ?? string.Empty);
    }

    public double StiffenerBarDiameter_mm
    {
        get => _stiffenerBarDiameter_mm;
        set => SetAndRecalc(ref _stiffenerBarDiameter_mm, value);
    }

    public string StiffenerShapeName
    {
        get => _stiffenerShapeName;
        set => SetAndRecalc(ref _stiffenerShapeName, value ?? string.Empty);
    }

    public double StiffenerOverlapA_mm
    {
        get => _stiffenerOverlapA_mm;
        set => SetAndRecalc(ref _stiffenerOverlapA_mm, value);
    }

    public double StiffenerSpacing_mm
    {
        get => _stiffenerSpacing_mm;
        set => SetAndRecalc(ref _stiffenerSpacing_mm, value);
    }

    public double StiffenerBottomOffset_mm
    {
        get => _stiffenerBottomOffset_mm;
        set => SetAndRecalc(ref _stiffenerBottomOffset_mm, value);
    }

    public double StiffenerTopOffset_mm
    {
        get => _stiffenerTopOffset_mm;
        set => SetAndRecalc(ref _stiffenerTopOffset_mm, value);
    }

    public bool TopDowelEnabled
    {
        get => _topDowelEnabled;
        set => SetAndRecalc(ref _topDowelEnabled, value);
    }

    public string TopDowelBarType
    {
        get => _topDowelBarType;
        set => SetAndRecalc(ref _topDowelBarType, value ?? string.Empty);
    }

    public double TopDowelBarDiameter_mm
    {
        get => _topDowelBarDiameter_mm;
        set => SetAndRecalc(ref _topDowelBarDiameter_mm, value);
    }

    public string TopDowelShapeName
    {
        get => _topDowelShapeName;
        set => SetAndRecalc(ref _topDowelShapeName, value ?? string.Empty);
    }

    public string TopDowelHookType
    {
        get => _topDowelHookType;
        set => SetAndRecalc(ref _topDowelHookType, value ?? string.Empty);
    }

    public bool TopDowelHookPointsInward
    {
        get => _topDowelHookPointsInward;
        set => SetAndRecalc(ref _topDowelHookPointsInward, value);
    }

    public double TopDowelHeight_mm
    {
        get => _topDowelHeight_mm;
        set => SetAndRecalc(ref _topDowelHeight_mm, value);
    }

    public double TopDowelStartOffset_mm
    {
        get => _topDowelStartOffset_mm;
        set => SetAndRecalc(ref _topDowelStartOffset_mm, value);
    }

    public TopDowelPlacementMode TopDowelPlacementMode
    {
        get => _topDowelPlacementMode;
        set => SetAndRecalc(ref _topDowelPlacementMode, value);
    }

    public double TopDowelExtraClearance_mm
    {
        get => _topDowelExtraClearance_mm;
        set => SetAndRecalc(ref _topDowelExtraClearance_mm, value);
    }
    #endregion

    #region Tab 5: Naming & Visibilitas
    public string PresetName
    {
        get => _presetName;
        set
        {
            if (SetField(ref _presetName, value ?? string.Empty))
                RelayCommand.RaiseCanExecuteChanged();
        }
    }

    public string CommentTagPrefix
    {
        get => _commentTagPrefix;
        set => SetField(ref _commentTagPrefix, value ?? string.Empty);
    }

    public string ScheduleMark
    {
        get => _scheduleMark;
        set => SetField(ref _scheduleMark, value ?? string.Empty);
    }

    public bool SetPartitionFromHostName
    {
        get => _setPartitionFromHostName;
        set => SetField(ref _setPartitionFromHostName, value);
    }

    public bool SetUnobscuredInActive3D
    {
        get => _setUnobscuredInActive3D;
        set => SetField(ref _setUnobscuredInActive3D, value);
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
    #endregion

    #region Tab 5: PDA Test
    public bool PdaEnabled { get => _pdaEnabled; set => SetAndRecalc(ref _pdaEnabled, value); }

    public bool PdaExtraMainBarsEnabled { get => _pdaExtraMainBarsEnabled; set => SetAndRecalc(ref _pdaExtraMainBarsEnabled, value); }
    public string PdaExtraMainBarType { get => _pdaExtraMainBarType; set => SetAndRecalc(ref _pdaExtraMainBarType, value ?? string.Empty); }
    public double PdaExtraMainBarDiameter_mm { get => _pdaExtraMainBarDiameter_mm; set => SetAndRecalc(ref _pdaExtraMainBarDiameter_mm, value); }
    public string PdaExtraMainBarShape { get => _pdaExtraMainBarShape; set => SetAndRecalc(ref _pdaExtraMainBarShape, value ?? string.Empty); }
    public double PdaExtraMainBarLength_mm { get => _pdaExtraMainBarLength_mm; set => SetAndRecalc(ref _pdaExtraMainBarLength_mm, value); }
    public double PdaExtraMainBarTopAbove_mm { get => _pdaExtraMainBarTopAbove_mm; set => SetAndRecalc(ref _pdaExtraMainBarTopAbove_mm, value); }

    public bool PdaHeadSpiralEnabled { get => _pdaHeadSpiralEnabled; set => SetAndRecalc(ref _pdaHeadSpiralEnabled, value); }
    public string PdaHeadSpiralBarType { get => _pdaHeadSpiralBarType; set => SetAndRecalc(ref _pdaHeadSpiralBarType, value ?? string.Empty); }
    public double PdaHeadSpiralBarDiameter_mm { get => _pdaHeadSpiralBarDiameter_mm; set => SetAndRecalc(ref _pdaHeadSpiralBarDiameter_mm, value); }
    public string PdaHeadSpiralShape { get => _pdaHeadSpiralShape; set => SetAndRecalc(ref _pdaHeadSpiralShape, value ?? string.Empty); }
    public double PdaHeadSpiralHeight_mm { get => _pdaHeadSpiralHeight_mm; set => SetAndRecalc(ref _pdaHeadSpiralHeight_mm, value); }
    public double PdaHeadSpiralPitch_mm { get => _pdaHeadSpiralPitch_mm; set => SetAndRecalc(ref _pdaHeadSpiralPitch_mm, value); }
    public double PdaHeadSpiralTopAbove_mm { get => _pdaHeadSpiralTopAbove_mm; set => SetAndRecalc(ref _pdaHeadSpiralTopAbove_mm, value); }

    public double PdaMainStiffenerTopExtension_mm { get => _pdaMainStiffenerTopExtension_mm; set => SetAndRecalc(ref _pdaMainStiffenerTopExtension_mm, value); }
    public bool PdaHeadStiffenerEnabled { get => _pdaHeadStiffenerEnabled; set => SetAndRecalc(ref _pdaHeadStiffenerEnabled, value); }
    public string PdaHeadStiffenerBarType { get => _pdaHeadStiffenerBarType; set => SetAndRecalc(ref _pdaHeadStiffenerBarType, value ?? string.Empty); }
    public string PdaHeadStiffenerShape { get => _pdaHeadStiffenerShape; set => SetAndRecalc(ref _pdaHeadStiffenerShape, value ?? string.Empty); }
    public int PdaHeadStiffenerCount { get => _pdaHeadStiffenerCount; set => SetAndRecalc(ref _pdaHeadStiffenerCount, value); }
    public double PdaHeadStiffenerSpacing_mm { get => _pdaHeadStiffenerSpacing_mm; set => SetAndRecalc(ref _pdaHeadStiffenerSpacing_mm, value); }
    public double PdaHeadStiffenerTopAbove_mm { get => _pdaHeadStiffenerTopAbove_mm; set => SetAndRecalc(ref _pdaHeadStiffenerTopAbove_mm, value); }

    public bool PdaHeadMeshEnabled { get => _pdaHeadMeshEnabled; set => SetAndRecalc(ref _pdaHeadMeshEnabled, value); }
    public string PdaHeadMeshBarType { get => _pdaHeadMeshBarType; set => SetAndRecalc(ref _pdaHeadMeshBarType, value ?? string.Empty); }
    public double PdaHeadMeshBarDiameter_mm { get => _pdaHeadMeshBarDiameter_mm; set => SetAndRecalc(ref _pdaHeadMeshBarDiameter_mm, value); }
    public string PdaHeadMeshShape { get => _pdaHeadMeshShape; set => SetAndRecalc(ref _pdaHeadMeshShape, value ?? string.Empty); }
    public string PdaHeadMeshHookType { get => _pdaHeadMeshHookType; set => SetAndRecalc(ref _pdaHeadMeshHookType, value ?? string.Empty); }
    public double PdaHeadMeshSpacing_mm { get => _pdaHeadMeshSpacing_mm; set => SetAndRecalc(ref _pdaHeadMeshSpacing_mm, value); }
    public double PdaHeadMeshArraySpan_mm { get => _pdaHeadMeshArraySpan_mm; set => SetAndRecalc(ref _pdaHeadMeshArraySpan_mm, value); }
    public double PdaHeadMeshTopAbove_mm { get => _pdaHeadMeshTopAbove_mm; set => SetAndRecalc(ref _pdaHeadMeshTopAbove_mm, value); }
    public double PdaHeadMeshLayerStep_mm { get => _pdaHeadMeshLayerStep_mm; set => SetAndRecalc(ref _pdaHeadMeshLayerStep_mm, value); }
    #endregion

    #region Preview & Summary
    public CagePlan? CurrentPlan
    {
        get => _currentPlan;
        private set => SetField(ref _currentPlan, value);
    }

    public string SummaryText
    {
        get => _summaryText;
        private set => SetField(ref _summaryText, value);
    }

    public string TotalSetsText
    {
        get => _totalSetsText;
        private set => SetField(ref _totalSetsText, value);
    }

    public string TotalBarsText
    {
        get => _totalBarsText;
        private set => SetField(ref _totalBarsText, value);
    }

    public string EstimatedMassText
    {
        get => _estimatedMassText;
        private set => SetField(ref _estimatedMassText, value);
    }

    public string BreakdownByTypeText
    {
        get => _breakdownByTypeText;
        private set => SetField(ref _breakdownByTypeText, value);
    }

    public bool HasWarnings
    {
        get => _hasWarnings;
        private set => SetField(ref _hasWarnings, value);
    }
    #endregion

    public void ApplyConfig(RebarConfig config)
    {
        _isLoading = true;
        try
        {
            PresetName = config.PresetName;
            UseHostCoverParameters = config.UseHostCoverParameters;
            CoverSideOverride_mm = config.CoverSideOverride_mm;
            CoverBotOverride_mm = config.CoverBotOverride_mm;
            SpiralShapeName = config.SpiralShapeName;
            AutoTransferMissingStandards = config.AutoTransferMissingStandards;
            StandardTemplateRvtPath = config.StandardTemplateRvtPath;

            var l = config.Longitudinal;
            BarCount = l.BarCount;
            StartAngle_deg = l.StartAngle_deg;
            BarDiameter_mm = l.BarDiameter_mm;
            SpliceShiftDiameter_mm = l.SpliceShiftDiameter_mm;
            SpiralAllowance_mm = l.SpiralAllowance_mm;
            LapLength_mm = l.LapLength_mm;
            MaxStockLength_mm = l.MaxStockLength_mm;
            ProtrusionAboveTop_mm = l.ProtrusionAboveTop_mm;
            MainShapeName = l.ShapeName;
            BottomBarTypeName = l.BottomBarTypeName;
            TopBarTypeName = l.TopBarTypeName;
            BottomTypeZoneHeight_mm = l.BottomTypeZoneHeight_mm;
            EnableTopStagger50Percent = l.EnableTopStagger50Percent;
            SegmentationMode = l.SegmentationMode;

            CustomSegments.Clear();
            foreach (var seg in l.CustomSegments)
                CustomSegments.Add(new LongitudinalSegmentViewModel(seg, RecalculatePlan));

            SpiralZones.Clear();
            foreach (var zone in config.SpiralZonesFromTop)
                SpiralZones.Add(new SpiralZoneViewModel(zone, RecalculatePlan));

            var sp = config.SpliceSpiral;
            SpliceSpiralEnabled = sp.Enabled;
            SpliceSpiralBarType = sp.BarTypeName;
            SpliceSpiralBarDiameter_mm = sp.BarDiameter_mm;
            SpliceSpiralShapeName = sp.ShapeName;
            SpliceSpiralHeight_mm = sp.Height_mm;
            SpliceSpiralPitch_mm = sp.Pitch_mm;

            var st = config.StiffenerRing;
            StiffenerEnabled = st.Enabled;
            StiffenerBarType = st.BarTypeName;
            StiffenerBarDiameter_mm = st.BarDiameter_mm;
            StiffenerShapeName = st.ShapeName;
            StiffenerOverlapA_mm = st.OverlapArcLengthA_mm;
            StiffenerSpacing_mm = st.Spacing_mm;
            StiffenerBottomOffset_mm = st.BottomOffsetFromPileBottom_mm;
            StiffenerTopOffset_mm = st.TopOffsetBelowPileTop_mm;

            var td = config.TopDowel;
            TopDowelEnabled = td.Enabled;
            TopDowelBarType = td.BarTypeName;
            TopDowelBarDiameter_mm = td.BarDiameter_mm;
            TopDowelShapeName = td.ShapeName;
            TopDowelHookType = td.EndHookTypeName;
            TopDowelHookPointsInward = td.HookPointsInward;
            TopDowelHeight_mm = td.HeightAbovePileTop_mm;
            TopDowelStartOffset_mm = td.StartOffsetFromPileTop_mm;
            TopDowelPlacementMode = td.PlacementMode;
            TopDowelExtraClearance_mm = td.ExtraClearance_mm;

            var pda = config.PdaTest ?? new PdaTestConfig();
            PdaEnabled = pda.Enabled;
            PdaExtraMainBarsEnabled = pda.EnableExtraMainBars;
            PdaExtraMainBarType = pda.ExtraMainBarTypeName;
            PdaExtraMainBarDiameter_mm = pda.ExtraMainBarDiameter_mm;
            PdaExtraMainBarShape = pda.ExtraMainBarShapeName;
            PdaExtraMainBarLength_mm = pda.ExtraMainBarLength_mm;
            PdaExtraMainBarTopAbove_mm = pda.ExtraMainBarTopAbovePileTop_mm;
            PdaHeadSpiralEnabled = pda.EnableHeadSpiral;
            PdaHeadSpiralBarType = pda.HeadSpiralBarTypeName;
            PdaHeadSpiralBarDiameter_mm = pda.HeadSpiralBarDiameter_mm;
            PdaHeadSpiralShape = pda.HeadSpiralShapeName;
            PdaHeadSpiralHeight_mm = pda.HeadSpiralHeight_mm;
            PdaHeadSpiralPitch_mm = pda.HeadSpiralPitch_mm;
            PdaHeadSpiralTopAbove_mm = pda.HeadSpiralTopAbovePileTop_mm;
            PdaMainStiffenerTopExtension_mm = pda.MainStiffenerTopExtensionAbovePileTop_mm;
            PdaHeadStiffenerEnabled = pda.EnableHeadStiffenerRings;
            PdaHeadStiffenerBarType = pda.HeadStiffenerBarTypeName;
            PdaHeadStiffenerShape = pda.HeadStiffenerShapeName;
            PdaHeadStiffenerCount = pda.HeadStiffenerCount;
            PdaHeadStiffenerSpacing_mm = pda.HeadStiffenerSpacing_mm;
            PdaHeadStiffenerTopAbove_mm = pda.HeadStiffenerTopAbovePileTop_mm;
            PdaHeadMeshEnabled = pda.EnableHeadMesh;
            PdaHeadMeshBarType = pda.HeadMeshBarTypeName;
            PdaHeadMeshBarDiameter_mm = pda.HeadMeshBarDiameter_mm;
            PdaHeadMeshShape = pda.HeadMeshShapeName;
            PdaHeadMeshHookType = pda.HeadMeshHookTypeName;
            PdaHeadMeshSpacing_mm = pda.HeadMeshSpacing_mm;
            PdaHeadMeshArraySpan_mm = pda.HeadMeshArraySpan_mm;
            PdaHeadMeshTopAbove_mm = pda.HeadMeshTopAbovePileTop_mm;
            PdaHeadMeshLayerStep_mm = pda.HeadMeshLayerStep_mm;

            var nm = config.Naming;
            CommentTagPrefix = nm.CommentTagPrefix;
            ScheduleMark = nm.ScheduleMark;
            SetPartitionFromHostName = nm.SetPartitionFromHostName;
            SetUnobscuredInActive3D = nm.SetUnobscuredInActive3D;
            ReplaceExistingBuilderBars = nm.ReplaceExistingBuilderBars;
            Create3DColorFilters = nm.Create3DColorFilters;

            MarkConfigItemViewModel.LoadInto(MarkConfigItems, config.MarkConfigs, RebarConfig.CreateDefaultMarkConfigs(), RecalculatePlan);

            if (PresetNames.Contains(config.PresetName))
                SelectedPresetName = config.PresetName;
        }
        finally
        {
            _isLoading = false;
        }

        RecalculatePlan();
    }

    public RebarConfig ToRebarConfig()
    {
        return new RebarConfig
        {
            PresetName = PresetName,
            UseHostCoverParameters = UseHostCoverParameters,
            CoverSideOverride_mm = CoverSideOverride_mm,
            CoverBotOverride_mm = CoverBotOverride_mm,
            SpiralShapeName = SpiralShapeName,
            AutoTransferMissingStandards = AutoTransferMissingStandards,
            StandardTemplateRvtPath = StandardTemplateRvtPath,
            Longitudinal = new LongitudinalConfig
            {
                BarCount = BarCount,
                StartAngle_deg = StartAngle_deg,
                BarDiameter_mm = BarDiameter_mm,
                SpliceShiftDiameter_mm = SpliceShiftDiameter_mm,
                SpiralAllowance_mm = SpiralAllowance_mm,
                LapLength_mm = LapLength_mm,
                MaxStockLength_mm = MaxStockLength_mm,
                ProtrusionAboveTop_mm = ProtrusionAboveTop_mm,
                ShapeName = MainShapeName,
                BottomBarTypeName = BottomBarTypeName,
                TopBarTypeName = TopBarTypeName,
                BottomTypeZoneHeight_mm = BottomTypeZoneHeight_mm,
                EnableTopStagger50Percent = EnableTopStagger50Percent,
                SegmentationMode = SegmentationMode,
                CustomSegments = CustomSegments.Select(s => s.ToSpec()).ToList()
            },
            SpiralZonesFromTop = SpiralZones.Select(z => z.ToSpec()).ToList(),
            SpliceSpiral = new SpliceSpiralConfig
            {
                Enabled = SpliceSpiralEnabled,
                BarTypeName = SpliceSpiralBarType,
                BarDiameter_mm = SpliceSpiralBarDiameter_mm,
                ShapeName = SpliceSpiralShapeName,
                Height_mm = SpliceSpiralHeight_mm,
                Pitch_mm = SpliceSpiralPitch_mm
            },
            StiffenerRing = new StiffenerRingConfig
            {
                Enabled = StiffenerEnabled,
                BarTypeName = StiffenerBarType,
                BarDiameter_mm = StiffenerBarDiameter_mm,
                ShapeName = StiffenerShapeName,
                OverlapArcLengthA_mm = StiffenerOverlapA_mm,
                Spacing_mm = StiffenerSpacing_mm,
                BottomOffsetFromPileBottom_mm = StiffenerBottomOffset_mm,
                TopOffsetBelowPileTop_mm = StiffenerTopOffset_mm
            },
            TopDowel = new TopDowelConfig
            {
                Enabled = TopDowelEnabled,
                BarTypeName = TopDowelBarType,
                BarDiameter_mm = TopDowelBarDiameter_mm,
                ShapeName = TopDowelShapeName,
                EndHookTypeName = TopDowelHookType,
                HookPointsInward = TopDowelHookPointsInward,
                HeightAbovePileTop_mm = TopDowelHeight_mm,
                StartOffsetFromPileTop_mm = TopDowelStartOffset_mm,
                PlacementMode = TopDowelPlacementMode,
                ExtraClearance_mm = TopDowelExtraClearance_mm
            },
            PdaTest = new PdaTestConfig
            {
                Enabled = PdaEnabled,
                EnableExtraMainBars = PdaExtraMainBarsEnabled,
                ExtraMainBarTypeName = PdaExtraMainBarType,
                ExtraMainBarDiameter_mm = PdaExtraMainBarDiameter_mm,
                ExtraMainBarShapeName = PdaExtraMainBarShape,
                ExtraMainBarLength_mm = PdaExtraMainBarLength_mm,
                ExtraMainBarTopAbovePileTop_mm = PdaExtraMainBarTopAbove_mm,
                EnableHeadSpiral = PdaHeadSpiralEnabled,
                HeadSpiralBarTypeName = PdaHeadSpiralBarType,
                HeadSpiralBarDiameter_mm = PdaHeadSpiralBarDiameter_mm,
                HeadSpiralShapeName = PdaHeadSpiralShape,
                HeadSpiralHeight_mm = PdaHeadSpiralHeight_mm,
                HeadSpiralPitch_mm = PdaHeadSpiralPitch_mm,
                HeadSpiralTopAbovePileTop_mm = PdaHeadSpiralTopAbove_mm,
                MainStiffenerTopExtensionAbovePileTop_mm = PdaMainStiffenerTopExtension_mm,
                EnableHeadStiffenerRings = PdaHeadStiffenerEnabled,
                HeadStiffenerBarTypeName = PdaHeadStiffenerBarType,
                HeadStiffenerShapeName = PdaHeadStiffenerShape,
                HeadStiffenerCount = PdaHeadStiffenerCount,
                HeadStiffenerSpacing_mm = PdaHeadStiffenerSpacing_mm,
                HeadStiffenerTopAbovePileTop_mm = PdaHeadStiffenerTopAbove_mm,
                EnableHeadMesh = PdaHeadMeshEnabled,
                HeadMeshBarTypeName = PdaHeadMeshBarType,
                HeadMeshBarDiameter_mm = PdaHeadMeshBarDiameter_mm,
                HeadMeshShapeName = PdaHeadMeshShape,
                HeadMeshHookTypeName = PdaHeadMeshHookType,
                HeadMeshSpacing_mm = PdaHeadMeshSpacing_mm,
                HeadMeshArraySpan_mm = PdaHeadMeshArraySpan_mm,
                HeadMeshTopAbovePileTop_mm = PdaHeadMeshTopAbove_mm,
                HeadMeshLayerStep_mm = PdaHeadMeshLayerStep_mm
            },
            Naming = new NamingVisibilityConfig
            {
                CommentTagPrefix = CommentTagPrefix,
                ScheduleMark = ScheduleMark,
                SetPartitionFromHostName = SetPartitionFromHostName,
                SetUnobscuredInActive3D = SetUnobscuredInActive3D,
                ReplaceExistingBuilderBars = ReplaceExistingBuilderBars,
                Create3DColorFilters = Create3DColorFilters
            },
            MarkConfigs = MarkConfigItemViewModel.ToDictionary(MarkConfigItems)
        };
    }

    public void RecalculatePlan()
    {
        if (_isLoading) return;

        try
        {
            var config = ToRebarConfig();
            var plan = CageLayoutCalculator.Calculate(SelectedPreviewPile, config);
            CurrentPlan = plan;

            var s = plan.Summary;
            TotalSetsText = $"{s.TotalRebarSets} set";
            TotalBarsText = $"{s.TotalBarCount} batang";
            EstimatedMassText = $"{s.EstimatedTotalSteelMass_kg:N1} kg";

            var breakdown = s.SetCountsByType.Count > 0
                ? string.Join("  |  ", s.SetCountsByType.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}: {kv.Value}"))
                : "-";
            BreakdownByTypeText = breakdown;
            SummaryText = $"{TotalSetsText} • {TotalBarsText} • {EstimatedMassText}\nRincian: {breakdown}";

            Warnings.Clear();
            foreach (var w in plan.Warnings)
                Warnings.Add(w);
            HasWarnings = Warnings.Count > 0;
        }
        catch (Exception ex)
        {
            Warnings.Clear();
            Warnings.Add($"Parameter tidak valid: {ex.Message}");
            HasWarnings = true;
        }
    }

    private void RefreshPresetList()
    {
        try
        {
            _presetService.EnsureDefaultPreset();
            var names = _presetService.ListPresetNames();
            PresetNames.Clear();
            foreach (var name in names)
                PresetNames.Add(name);
        }
        catch
        {
            // Keep UI functional even if preset directory is inaccessible.
        }
    }

    private void ExecuteLoadPreset()
    {
        if (string.IsNullOrWhiteSpace(SelectedPresetName)) return;
        try
        {
            var loaded = _presetService.LoadPreset(SelectedPresetName);
            if (loaded is not null)
                ApplyConfig(loaded);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Gagal memuat preset: {ex.Message}", "Preset Error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ExecuteSavePreset()
    {
        if (string.IsNullOrWhiteSpace(PresetName)) return;
        try
        {
            var config = ToRebarConfig();
            _presetService.SavePreset(config);
            RefreshPresetList();
            SelectedPresetName = config.PresetName;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Gagal menyimpan preset: {ex.Message}", "Preset Error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ExecuteResetDefault()
    {
        ApplyConfig(RebarConfig.CreateHbr2Dia1800Default());
    }

    private void ExecuteLoadPdaDefault()
    {
        ApplyConfig(RebarConfig.CreateHbr2Dia1800PdaDefault());
    }

    private void ExecuteBrowseTemplateRvt()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Pilih File Template Revit (.rvt) untuk Auto-Transfer Rebar",
            Filter = "Revit Project (*.rvt)|*.rvt|All Files (*.*)|*.*"
        };
        if (dialog.ShowDialog() == true)
            StandardTemplateRvtPath = dialog.FileName;
    }

    private void ExecuteImportPreset()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Import Konfigurasi Preset (JSON)",
            Filter = "JSON Preset (*.json)|*.json|All Files (*.*)|*.*"
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            var imported = _presetService.ImportFromFile(dialog.FileName);
            if (imported is not null)
                ApplyConfig(imported);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Gagal mengimpor preset: {ex.Message}", "Import Error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ExecuteExportPreset()
    {
        var dialog = new SaveFileDialog
        {
            Title = "Export Konfigurasi Preset (JSON)",
            Filter = "JSON Preset (*.json)|*.json|All Files (*.*)|*.*",
            FileName = $"{(string.IsNullOrWhiteSpace(PresetName) ? "BoredpilePreset" : PresetName)}.json"
        };
        if (dialog.ShowDialog() != true) return;

        try
        {
            _presetService.ExportToFile(ToRebarConfig(), dialog.FileName);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Gagal mengekspor preset: {ex.Message}", "Export Error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ExecuteAddSegment()
    {
        int nextIdx = CustomSegments.Count > 0 ? CustomSegments.Max(s => s.SegmentIndex) + 1 : 1;
        var item = new LongitudinalSegmentViewModel(RecalculatePlan)
        {
            SegmentIndex = nextIdx,
            BarTypeName = TopBarTypeName,
            Length_mm = 12000.0
        };
        CustomSegments.Add(item);
        SelectedCustomSegment = item;
        RecalculatePlan();
    }

    private void ExecuteRemoveSegment()
    {
        if (SelectedCustomSegment is null) return;
        CustomSegments.Remove(SelectedCustomSegment);
        SelectedCustomSegment = CustomSegments.LastOrDefault();
        RecalculatePlan();
    }

    private void ExecuteAddSpiralZone()
    {
        var item = new SpiralZoneViewModel(RecalculatePlan)
        {
            ZoneName = $"Zona {SpiralZones.Count + 1}",
            BarTypeName = Catalog.BarTypeNames.FirstOrDefault() ?? "B2a",
            BarDiameter_mm = 15.9,
            Height_mm = 5000.0,
            Pitch_mm = 200.0
        };
        SpiralZones.Add(item);
        SelectedSpiralZone = item;
        RecalculatePlan();
    }

    private void ExecuteRemoveSpiralZone()
    {
        if (SelectedSpiralZone is null || SpiralZones.Count <= 1) return;
        SpiralZones.Remove(SelectedSpiralZone);
        SelectedSpiralZone = SpiralZones.LastOrDefault();
        RecalculatePlan();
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
