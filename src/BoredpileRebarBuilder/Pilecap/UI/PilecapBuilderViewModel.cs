using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using BoredpileRebarBuilder.Models;
using BoredpileRebarBuilder.Pilecap.Core;
using BoredpileRebarBuilder.Pilecap.Models;
using BoredpileRebarBuilder.Pilecap.Services;
using BoredpileRebarBuilder.UI;

namespace BoredpileRebarBuilder.Pilecap.UI;

internal sealed class PilecapRelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    public PilecapRelayCommand(Action execute, Func<bool>? canExecute = null)
        : this(_ => execute(), canExecute is null ? null : _ => canExecute())
    {
    }

    public PilecapRelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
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

public sealed class ChairRowViewModel : INotifyPropertyChanged
{
    private readonly Action? _onChanged;
    private string _name = string.Empty;
    private double _yCenter_mm;
    private double _xSpan_mm = 2000.0;
    private int _count = 2;

    public ChairRowViewModel(Action? onChanged = null)
    {
        _onChanged = onChanged;
    }

    public ChairRowViewModel(ChairRowConfig spec, Action? onChanged = null)
        : this(onChanged)
    {
        _name = spec.Name;
        _yCenter_mm = spec.YCenter_mm;
        _xSpan_mm = spec.XSpan_mm;
        _count = spec.Count;
    }

    public string Name
    {
        get => _name;
        set { if (SetField(ref _name, value ?? string.Empty)) _onChanged?.Invoke(); }
    }

    public double YCenter_mm
    {
        get => _yCenter_mm;
        set { if (SetField(ref _yCenter_mm, value)) _onChanged?.Invoke(); }
    }

    public double XSpan_mm
    {
        get => _xSpan_mm;
        set { if (SetField(ref _xSpan_mm, value)) _onChanged?.Invoke(); }
    }

    public int Count
    {
        get => _count;
        set { if (SetField(ref _count, value)) _onChanged?.Invoke(); }
    }

    public ChairRowConfig ToConfig() => new()
    {
        Name = Name,
        YCenter_mm = YCenter_mm,
        XSpan_mm = XSpan_mm,
        Count = Count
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

public sealed class BreakdownRow
{
    public string Role { get; init; } = string.Empty;
    public string BarType { get; init; } = string.Empty;
    public int Sets { get; init; }
    public int Bars { get; init; }
    public string BarsDisplay { get; init; } = string.Empty;
}

public sealed class PilecapBuilderViewModel : INotifyPropertyChanged
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");

    private static readonly string[] DefaultBarTypes =
    {
        "C1", "C2a", "C2b", "C3a", "C3b", "C3c", "C4", "C5", "C5a", "C6", "C7"
    };

    private static readonly string[] DefaultShapes =
    {
        "M_00", "M_17", "M_17A", "M_26", "M_T9"
    };

    private static readonly string[] DefaultHooks =
    {
        "Stirrup/Tie Seismic - 135 deg.",
        "Stirrup/Tie - 90 deg.",
        "Standard - 90 deg.",
        "Standard - 180 deg."
    };

    private readonly PilecapPresetService _presetService = new();
    private bool _isLoading;

    private PilecapGeometryInfo _selectedPreviewHost;
    private string _presetName = "HBR2-Pilecap-P147S";
    private string? _selectedPresetName;

    // Covers
    private bool _useHostCovers = true;
    private double _coverTop_mm = 75.0;
    private double _coverBot_mm = 75.0;
    private double _coverSide_mm = 75.0;

    // C1: TopTransversal
    private bool _topTransversalEnabled = true;
    private string _topTransversalBarTypeName = "C1";
    private string _topTransversalShapeName = "M_17";
    private double _topTransversalBarDiameter_mm = 15.9;
    private double _topTransversalSpacing_mm = 150.0;

    // C2a/C2b: TopLongitudinal
    private bool _topLongitudinalEnabled = true;
    private string _topLongitudinalSegmentABarTypeName = "C2a";
    private string _topLongitudinalSegmentBBarTypeName = "C2b";
    private string _topLongitudinalShapeName = "M_17A";
    private string _topLongitudinalUnsplicedShapeName = "M_17";
    private double _topLongitudinalBarDiameter_mm = 15.9;
    private double _topLongitudinalSpacing_mm = 100.0;
    private bool _topLongitudinalAutoSplice = true;
    private double _topLongitudinalMaxBarLength_mm = 12000.0;
    private double _topLongitudinalLapLength_mm = 900.0;
    private double _topLongitudinalShortSegmentOuterLength_mm = 2500.0;

    // C3a/C3b/C3c: BottomLongitudinal
    private bool _bottomLongitudinalEnabled = true;
    private string _bottomLongitudinalStraightBarTypeName = "C3a";
    private string _bottomLongitudinalStraightShapeName = "M_00";
    private string _bottomLongitudinalShortSpliceBarTypeName = "C3b";
    private string _bottomLongitudinalLongSpliceBarTypeName = "C3c";
    private string _bottomLongitudinalSpliceShapeName = "M_17A";
    private double _bottomLongitudinalBarDiameter_mm = 32.3;
    private double _bottomLongitudinalSpacing_mm = 100.0;
    private double _bottomLongitudinalVerticalLegHeightFromBottom_mm = 1000.0;
    private double _bottomLongitudinalSpliceShortOuterLength_mm = 1530.0;
    private double _bottomLongitudinalSpliceLongOuterLength_mm = 11000.0;
    private bool _bottomLongitudinalAutoSpliceFallback = true;
    private double _bottomLongitudinalMaxBarLength_mm = 12000.0;
    private double _bottomLongitudinalLapLength_mm = 1280.0;

    // C4: BottomTransversal
    private bool _bottomTransversalEnabled = true;
    private string _bottomTransversalBarTypeName = "C4";
    private string _bottomTransversalShapeName = "M_17";
    private double _bottomTransversalBarDiameter_mm = 32.3;
    private double _bottomTransversalSpacing_mm = 150.0;
    private double _bottomTransversalLegTotalDim_mm = 840.0;

    // C5/C5a: SideSkin
    private bool _sideSkinEnabled = true;
    private string _sideSkinEndBarTypeName = "C5";
    private string _sideSkinEndShapeName = "M_17";
    private string _sideSkinSideBarTypeName = "C5a";
    private string _sideSkinSideShapeName = "M_00";
    private double _sideSkinBarDiameter_mm = 15.9;
    private int _sideSkinCountPerFace = 7;
    private double _sideSkinC5YInsetFromOuterFace_mm = 96.8;
    private double _sideSkinC5LegIntoSpan_mm = 1478.2;
    private double _sideSkinC5ZBottom_mm = -2088.0;
    private double _sideSkinC5ZTop_mm = -287.0;
    private double _sideSkinC5aOverlapWithC5_mm = 975.0;
    private double _sideSkinC5aZBottom_mm = -2057.2;
    private double _sideSkinC5aZTop_mm = -315.5;

    // C6: ShearTie
    private bool _shearTieEnabled = true;
    private string _shearTieBarTypeName = "C6";
    private string _shearTieShapeName = "M_T9";
    private double _shearTieBarDiameter_mm = 15.9;
    private double _shearTieSpacingX_mm = 300.0;
    private double _shearTieSpacingY_mm = 300.0;
    private double _shearTieRowEdgeMargin_mm = 450.0;
    private string _shearTieStartHookTypeName = "Stirrup/Tie Seismic - 135 deg.";
    private string _shearTieEndHookTypeName = "Stirrup/Tie - 90 deg.";
    private bool _shearTieAutoCutoutAroundPilesAndPier = true;
    private double _shearTiePileClearance_mm = 50.0;
    private double _shearTiePierClearance_mm = 100.0;
    private bool _shearTieExcludeBeyondOuterPiles = true;

    // C7: SupportChair
    private bool _supportChairEnabled = true;
    private string _supportChairBarTypeName = "C7";
    private string _supportChairShapeName = "M_26";
    private double _supportChairBarDiameter_mm = 25.4;
    private double _supportChairBottomOffset_mm = 25.0;
    private double _supportChairTopCover_mm = 75.0;
    private double _supportChairTopFlatDimD_mm = 500.0;
    private string _supportChairHookTypeName = "Standard - 90 deg.";
    private ChairRowViewModel? _selectedChairRow;

    // Naming & Idempotency
    private string _commentTagPrefix = "PCBuilder:";
    private bool _replaceExistingBuilderBars = true;
    private string _scheduleMark = string.Empty;
    private bool _setPartitionFromHostName = true;
    private bool _setUnobscuredInActive3D = true;

    // Live output
    private PilecapPlan? _currentPlan;
    private int _totalSets;
    private int _totalBars;
    private string _totalSummaryText = "0 set / 0 btg";
    private string _warningsText = string.Empty;
    private bool _hasWarnings;

    public PilecapBuilderViewModel(
        IReadOnlyList<PilecapGeometryInfo> pilecaps,
        DocumentRebarCatalog catalog,
        PilecapRebarConfig initialConfig)
    {
        var hostList = pilecaps is { Count: > 0 }
            ? pilecaps
            : new[] { PilecapGeometryInfo.CreateHbr2P147SSample() };

        SelectedHosts = new ObservableCollection<PilecapGeometryInfo>(hostList);
        _selectedPreviewHost = SelectedHosts[0];

        DocumentRebarCatalog sourceCatalog = catalog ?? new DocumentRebarCatalog();
        BarTypeNames = new ObservableCollection<string>(MergeNames(sourceCatalog.BarTypeNames, DefaultBarTypes));
        ShapeNames = new ObservableCollection<string>(MergeNames(sourceCatalog.ShapeNames, DefaultShapes));
        HookTypeNames = new ObservableCollection<string>(MergeNames(sourceCatalog.HookTypeNames, DefaultHooks));

        PresetNames = new ObservableCollection<string>();
        ChairRows = new ObservableCollection<ChairRowViewModel>();
        BreakdownRows = new ObservableCollection<BreakdownRow>();
        Warnings = new ObservableCollection<string>();
        MarkConfigItems = new ObservableCollection<MarkConfigItemViewModel>();

        LoadPresetCommand = new PilecapRelayCommand(LoadPreset, () => !string.IsNullOrWhiteSpace(SelectedPresetName));
        SavePresetCommand = new PilecapRelayCommand(SavePreset, () => !string.IsNullOrWhiteSpace(PresetName));
        ResetDefaultCommand = new PilecapRelayCommand(ResetDefault);
        AddChairRowCommand = new PilecapRelayCommand(ExecuteAddChairRow);
        RemoveChairRowCommand = new PilecapRelayCommand(ExecuteRemoveChairRow, () => SelectedChairRow is not null);
        BrowseTemplateRvtCommand = new PilecapRelayCommand(ExecuteBrowseTemplateRvt);
        EnableAllMarksCommand = new PilecapRelayCommand(() => { foreach (var m in MarkConfigItems) m.Enabled = true; });
        ResetMarkConfigsCommand = new PilecapRelayCommand(() =>
        {
            MarkConfigItemViewModel.LoadInto(MarkConfigItems, null, PilecapRebarConfig.CreateDefaultMarkConfigs(), RecalculatePlan);
            RecalculatePlan();
        });

        RefreshPresetList();
        ApplyConfig(initialConfig ?? PilecapRebarConfig.CreateHbr2P147SDefault());
    }

    public ObservableCollection<PilecapGeometryInfo> SelectedHosts { get; }
    public ObservableCollection<string> PresetNames { get; }
    public ObservableCollection<string> BarTypeNames { get; }
    public ObservableCollection<string> ShapeNames { get; }
    public ObservableCollection<string> HookTypeNames { get; }
    public ObservableCollection<ChairRowViewModel> ChairRows { get; }
    public ObservableCollection<BreakdownRow> BreakdownRows { get; }
    public ObservableCollection<string> Warnings { get; }
    public ObservableCollection<MarkConfigItemViewModel> MarkConfigItems { get; }

    public ICommand LoadPresetCommand { get; }
    public ICommand SavePresetCommand { get; }
    public ICommand BrowseTemplateRvtCommand { get; }
    public ICommand ResetDefaultCommand { get; }
    public ICommand AddChairRowCommand { get; }
    public ICommand RemoveChairRowCommand { get; }
    public ICommand EnableAllMarksCommand { get; }
    public ICommand ResetMarkConfigsCommand { get; }

    public PilecapGeometryInfo SelectedPreviewHost
    {
        get => _selectedPreviewHost;
        set
        {
            if (value is null || ReferenceEquals(_selectedPreviewHost, value)) return;
            _selectedPreviewHost = value;
            OnPropertyChanged();
            NotifyHostSummaryChanged();
            RecalculatePlan();
        }
    }

    public string HostCountText =>
        SelectedHosts.Count == 1
            ? $"1 pilecap terpilih ({SelectedPreviewHost.HostName})"
            : $"{SelectedHosts.Count} pilecap terpilih";

    public string HostSummaryBadgeText =>
        $"{SelectedHosts.Count} Host  |  {SelectedPreviewHost.HostName}: " +
        $"{SelectedPreviewHost.WidthX_mm.ToString("N0", IdCulture)}×{SelectedPreviewHost.LengthY_mm.ToString("N0", IdCulture)}×{SelectedPreviewHost.HeightZ_mm.ToString("N0", IdCulture)} mm";

    public string HostDimensionsText =>
        $"{SelectedPreviewHost.WidthX_mm.ToString("N0", IdCulture)} × " +
        $"{SelectedPreviewHost.LengthY_mm.ToString("N0", IdCulture)} × " +
        $"{SelectedPreviewHost.HeightZ_mm.ToString("N0", IdCulture)} mm";

    public string LeanConcreteText =>
        $"{SelectedPreviewHost.LeanConcreteThickness_mm.ToString("N0", IdCulture)} mm";

    public string DetectedPilesSummaryText
    {
        get
        {
            int count = SelectedPreviewHost.DetectedPiles.Count;
            if (count == 0) return "0 tiang (tidak terdeteksi)";
            double avgDia = SelectedPreviewHost.DetectedPiles.Average(p => p.Radius_mm * 2.0);
            return $"{count} tiang (Ø{avgDia.ToString("N0", IdCulture)} mm)";
        }
    }

    public string DetectedPierSummaryText
    {
        get
        {
            DetectedPierFootprint pier = SelectedPreviewHost.DetectedPier;
            if (!pier.HasPier) return "Tidak ada";
            double w = pier.MaxX_mm - pier.MinX_mm;
            double l = pier.MaxY_mm - pier.MinY_mm;
            return $"Ada — {w.ToString("N0", IdCulture)} × {l.ToString("N0", IdCulture)} mm";
        }
    }

    public string HostCoverSummaryText =>
        $"Top {SelectedPreviewHost.CoverTop_mm:N0} / Bot {SelectedPreviewHost.CoverBot_mm:N0} / Sisi {SelectedPreviewHost.CoverSide_mm:N0} mm";

    public string PresetName
    {
        get => _presetName;
        set
        {
            if (SetField(ref _presetName, value ?? string.Empty))
                PilecapRelayCommand.RaiseCanExecuteChanged();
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
                PilecapRelayCommand.RaiseCanExecuteChanged();
            }
        }
    }

    private bool _autoTransferMissingStandards = true;
    private string _standardTemplateRvtPath =
        @"D:\HARBOUR ROAD 2\DATA BIM\LOD 350\Tulangan Selatan\Struktur Dimensi P147.S Tulangan TPLT 2.rvt";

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

    private void ExecuteBrowseTemplateRvt()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Pilih File Template Revit (.rvt) untuk Auto-Transfer Rebar",
            Filter = "Revit Project (*.rvt)|*.rvt|All Files (*.*)|*.*"
        };
        if (dialog.ShowDialog() == true)
            StandardTemplateRvtPath = dialog.FileName;
    }

    // Covers
    public bool UseHostCovers
    {
        get => _useHostCovers;
        set
        {
            if (SetField(ref _useHostCovers, value))
            {
                OnPropertyChanged(nameof(IsCoverOverrideEnabled));
                RecalculatePlan();
            }
        }
    }

    public bool IsCoverOverrideEnabled => !UseHostCovers;

    public double CoverTop_mm
    {
        get => _coverTop_mm;
        set => SetAndRecalc(ref _coverTop_mm, value);
    }

    public double CoverBot_mm
    {
        get => _coverBot_mm;
        set => SetAndRecalc(ref _coverBot_mm, value);
    }

    public double CoverSide_mm
    {
        get => _coverSide_mm;
        set => SetAndRecalc(ref _coverSide_mm, value);
    }

    // C1: TopTransversal
    public bool TopTransversalEnabled
    {
        get => _topTransversalEnabled;
        set => SetAndRecalc(ref _topTransversalEnabled, value);
    }

    public string TopTransversalBarTypeName
    {
        get => _topTransversalBarTypeName;
        set => SetAndRecalc(ref _topTransversalBarTypeName, value ?? string.Empty);
    }

    public string TopTransversalShapeName
    {
        get => _topTransversalShapeName;
        set => SetAndRecalc(ref _topTransversalShapeName, value ?? string.Empty);
    }

    public double TopTransversalBarDiameter_mm
    {
        get => _topTransversalBarDiameter_mm;
        set => SetAndRecalc(ref _topTransversalBarDiameter_mm, value);
    }

    public double TopTransversalSpacing_mm
    {
        get => _topTransversalSpacing_mm;
        set => SetAndRecalc(ref _topTransversalSpacing_mm, value);
    }

    // C2a/C2b: TopLongitudinal
    public bool TopLongitudinalEnabled
    {
        get => _topLongitudinalEnabled;
        set => SetAndRecalc(ref _topLongitudinalEnabled, value);
    }

    public string TopLongitudinalSegmentABarTypeName
    {
        get => _topLongitudinalSegmentABarTypeName;
        set => SetAndRecalc(ref _topLongitudinalSegmentABarTypeName, value ?? string.Empty);
    }

    public string TopLongitudinalSegmentBBarTypeName
    {
        get => _topLongitudinalSegmentBBarTypeName;
        set => SetAndRecalc(ref _topLongitudinalSegmentBBarTypeName, value ?? string.Empty);
    }

    public string TopLongitudinalShapeName
    {
        get => _topLongitudinalShapeName;
        set => SetAndRecalc(ref _topLongitudinalShapeName, value ?? string.Empty);
    }

    public string TopLongitudinalUnsplicedShapeName
    {
        get => _topLongitudinalUnsplicedShapeName;
        set => SetAndRecalc(ref _topLongitudinalUnsplicedShapeName, value ?? string.Empty);
    }

    public double TopLongitudinalBarDiameter_mm
    {
        get => _topLongitudinalBarDiameter_mm;
        set => SetAndRecalc(ref _topLongitudinalBarDiameter_mm, value);
    }

    public double TopLongitudinalSpacing_mm
    {
        get => _topLongitudinalSpacing_mm;
        set => SetAndRecalc(ref _topLongitudinalSpacing_mm, value);
    }

    public bool TopLongitudinalAutoSplice
    {
        get => _topLongitudinalAutoSplice;
        set => SetAndRecalc(ref _topLongitudinalAutoSplice, value);
    }

    public double TopLongitudinalMaxBarLength_mm
    {
        get => _topLongitudinalMaxBarLength_mm;
        set => SetAndRecalc(ref _topLongitudinalMaxBarLength_mm, value);
    }

    public double TopLongitudinalLapLength_mm
    {
        get => _topLongitudinalLapLength_mm;
        set => SetAndRecalc(ref _topLongitudinalLapLength_mm, value);
    }

    public double TopLongitudinalShortSegmentOuterLength_mm
    {
        get => _topLongitudinalShortSegmentOuterLength_mm;
        set => SetAndRecalc(ref _topLongitudinalShortSegmentOuterLength_mm, value);
    }

    // C3a/C3b/C3c: BottomLongitudinal
    public bool BottomLongitudinalEnabled
    {
        get => _bottomLongitudinalEnabled;
        set => SetAndRecalc(ref _bottomLongitudinalEnabled, value);
    }

    public string BottomLongitudinalStraightBarTypeName
    {
        get => _bottomLongitudinalStraightBarTypeName;
        set => SetAndRecalc(ref _bottomLongitudinalStraightBarTypeName, value ?? string.Empty);
    }

    public string BottomLongitudinalStraightShapeName
    {
        get => _bottomLongitudinalStraightShapeName;
        set => SetAndRecalc(ref _bottomLongitudinalStraightShapeName, value ?? string.Empty);
    }

    public string BottomLongitudinalShortSpliceBarTypeName
    {
        get => _bottomLongitudinalShortSpliceBarTypeName;
        set => SetAndRecalc(ref _bottomLongitudinalShortSpliceBarTypeName, value ?? string.Empty);
    }

    public string BottomLongitudinalLongSpliceBarTypeName
    {
        get => _bottomLongitudinalLongSpliceBarTypeName;
        set => SetAndRecalc(ref _bottomLongitudinalLongSpliceBarTypeName, value ?? string.Empty);
    }

    public string BottomLongitudinalSpliceShapeName
    {
        get => _bottomLongitudinalSpliceShapeName;
        set => SetAndRecalc(ref _bottomLongitudinalSpliceShapeName, value ?? string.Empty);
    }

    public double BottomLongitudinalBarDiameter_mm
    {
        get => _bottomLongitudinalBarDiameter_mm;
        set => SetAndRecalc(ref _bottomLongitudinalBarDiameter_mm, value);
    }

    public double BottomLongitudinalSpacing_mm
    {
        get => _bottomLongitudinalSpacing_mm;
        set => SetAndRecalc(ref _bottomLongitudinalSpacing_mm, value);
    }

    public double BottomLongitudinalVerticalLegHeightFromBottom_mm
    {
        get => _bottomLongitudinalVerticalLegHeightFromBottom_mm;
        set => SetAndRecalc(ref _bottomLongitudinalVerticalLegHeightFromBottom_mm, value);
    }

    public double BottomLongitudinalSpliceShortOuterLength_mm
    {
        get => _bottomLongitudinalSpliceShortOuterLength_mm;
        set => SetAndRecalc(ref _bottomLongitudinalSpliceShortOuterLength_mm, value);
    }

    public double BottomLongitudinalSpliceLongOuterLength_mm
    {
        get => _bottomLongitudinalSpliceLongOuterLength_mm;
        set => SetAndRecalc(ref _bottomLongitudinalSpliceLongOuterLength_mm, value);
    }

    public bool BottomLongitudinalAutoSpliceFallback
    {
        get => _bottomLongitudinalAutoSpliceFallback;
        set => SetAndRecalc(ref _bottomLongitudinalAutoSpliceFallback, value);
    }

    public double BottomLongitudinalMaxBarLength_mm
    {
        get => _bottomLongitudinalMaxBarLength_mm;
        set => SetAndRecalc(ref _bottomLongitudinalMaxBarLength_mm, value);
    }

    public double BottomLongitudinalLapLength_mm
    {
        get => _bottomLongitudinalLapLength_mm;
        set => SetAndRecalc(ref _bottomLongitudinalLapLength_mm, value);
    }

    // C4: BottomTransversal
    public bool BottomTransversalEnabled
    {
        get => _bottomTransversalEnabled;
        set => SetAndRecalc(ref _bottomTransversalEnabled, value);
    }

    public string BottomTransversalBarTypeName
    {
        get => _bottomTransversalBarTypeName;
        set => SetAndRecalc(ref _bottomTransversalBarTypeName, value ?? string.Empty);
    }

    public string BottomTransversalShapeName
    {
        get => _bottomTransversalShapeName;
        set => SetAndRecalc(ref _bottomTransversalShapeName, value ?? string.Empty);
    }

    public double BottomTransversalBarDiameter_mm
    {
        get => _bottomTransversalBarDiameter_mm;
        set => SetAndRecalc(ref _bottomTransversalBarDiameter_mm, value);
    }

    public double BottomTransversalSpacing_mm
    {
        get => _bottomTransversalSpacing_mm;
        set => SetAndRecalc(ref _bottomTransversalSpacing_mm, value);
    }

    public double BottomTransversalLegTotalDim_mm
    {
        get => _bottomTransversalLegTotalDim_mm;
        set => SetAndRecalc(ref _bottomTransversalLegTotalDim_mm, value);
    }

    // C5/C5a: SideSkin
    public bool SideSkinEnabled
    {
        get => _sideSkinEnabled;
        set => SetAndRecalc(ref _sideSkinEnabled, value);
    }

    public string SideSkinEndBarTypeName
    {
        get => _sideSkinEndBarTypeName;
        set => SetAndRecalc(ref _sideSkinEndBarTypeName, value ?? string.Empty);
    }

    public string SideSkinEndShapeName
    {
        get => _sideSkinEndShapeName;
        set => SetAndRecalc(ref _sideSkinEndShapeName, value ?? string.Empty);
    }

    public string SideSkinSideBarTypeName
    {
        get => _sideSkinSideBarTypeName;
        set => SetAndRecalc(ref _sideSkinSideBarTypeName, value ?? string.Empty);
    }

    public string SideSkinSideShapeName
    {
        get => _sideSkinSideShapeName;
        set => SetAndRecalc(ref _sideSkinSideShapeName, value ?? string.Empty);
    }

    public double SideSkinBarDiameter_mm
    {
        get => _sideSkinBarDiameter_mm;
        set => SetAndRecalc(ref _sideSkinBarDiameter_mm, value);
    }

    public int SideSkinCountPerFace
    {
        get => _sideSkinCountPerFace;
        set => SetAndRecalc(ref _sideSkinCountPerFace, value);
    }

    public double SideSkinC5YInsetFromOuterFace_mm
    {
        get => _sideSkinC5YInsetFromOuterFace_mm;
        set => SetAndRecalc(ref _sideSkinC5YInsetFromOuterFace_mm, value);
    }

    public double SideSkinC5LegIntoSpan_mm
    {
        get => _sideSkinC5LegIntoSpan_mm;
        set => SetAndRecalc(ref _sideSkinC5LegIntoSpan_mm, value);
    }

    public double SideSkinC5ZBottom_mm
    {
        get => _sideSkinC5ZBottom_mm;
        set => SetAndRecalc(ref _sideSkinC5ZBottom_mm, value);
    }

    public double SideSkinC5ZTop_mm
    {
        get => _sideSkinC5ZTop_mm;
        set => SetAndRecalc(ref _sideSkinC5ZTop_mm, value);
    }

    public double SideSkinC5aOverlapWithC5_mm
    {
        get => _sideSkinC5aOverlapWithC5_mm;
        set => SetAndRecalc(ref _sideSkinC5aOverlapWithC5_mm, value);
    }

    public double SideSkinC5aZBottom_mm
    {
        get => _sideSkinC5aZBottom_mm;
        set => SetAndRecalc(ref _sideSkinC5aZBottom_mm, value);
    }

    public double SideSkinC5aZTop_mm
    {
        get => _sideSkinC5aZTop_mm;
        set => SetAndRecalc(ref _sideSkinC5aZTop_mm, value);
    }

    // C6: ShearTie
    public bool ShearTieEnabled
    {
        get => _shearTieEnabled;
        set => SetAndRecalc(ref _shearTieEnabled, value);
    }

    public string ShearTieBarTypeName
    {
        get => _shearTieBarTypeName;
        set => SetAndRecalc(ref _shearTieBarTypeName, value ?? string.Empty);
    }

    public string ShearTieShapeName
    {
        get => _shearTieShapeName;
        set => SetAndRecalc(ref _shearTieShapeName, value ?? string.Empty);
    }

    public double ShearTieBarDiameter_mm
    {
        get => _shearTieBarDiameter_mm;
        set => SetAndRecalc(ref _shearTieBarDiameter_mm, value);
    }

    public double ShearTieSpacingX_mm
    {
        get => _shearTieSpacingX_mm;
        set => SetAndRecalc(ref _shearTieSpacingX_mm, value);
    }

    public double ShearTieSpacingY_mm
    {
        get => _shearTieSpacingY_mm;
        set => SetAndRecalc(ref _shearTieSpacingY_mm, value);
    }

    public double ShearTieRowEdgeMargin_mm
    {
        get => _shearTieRowEdgeMargin_mm;
        set => SetAndRecalc(ref _shearTieRowEdgeMargin_mm, value);
    }

    public string ShearTieStartHookTypeName
    {
        get => _shearTieStartHookTypeName;
        set => SetAndRecalc(ref _shearTieStartHookTypeName, value ?? string.Empty);
    }

    public string ShearTieEndHookTypeName
    {
        get => _shearTieEndHookTypeName;
        set => SetAndRecalc(ref _shearTieEndHookTypeName, value ?? string.Empty);
    }

    public bool ShearTieAutoCutoutAroundPilesAndPier
    {
        get => _shearTieAutoCutoutAroundPilesAndPier;
        set => SetAndRecalc(ref _shearTieAutoCutoutAroundPilesAndPier, value);
    }

    public double ShearTiePileClearance_mm
    {
        get => _shearTiePileClearance_mm;
        set => SetAndRecalc(ref _shearTiePileClearance_mm, value);
    }

    public double ShearTiePierClearance_mm
    {
        get => _shearTiePierClearance_mm;
        set => SetAndRecalc(ref _shearTiePierClearance_mm, value);
    }

    public bool ShearTieExcludeBeyondOuterPiles
    {
        get => _shearTieExcludeBeyondOuterPiles;
        set => SetAndRecalc(ref _shearTieExcludeBeyondOuterPiles, value);
    }

    // C7: SupportChair
    public bool SupportChairEnabled
    {
        get => _supportChairEnabled;
        set => SetAndRecalc(ref _supportChairEnabled, value);
    }

    public string SupportChairBarTypeName
    {
        get => _supportChairBarTypeName;
        set => SetAndRecalc(ref _supportChairBarTypeName, value ?? string.Empty);
    }

    public string SupportChairShapeName
    {
        get => _supportChairShapeName;
        set => SetAndRecalc(ref _supportChairShapeName, value ?? string.Empty);
    }

    public double SupportChairBarDiameter_mm
    {
        get => _supportChairBarDiameter_mm;
        set => SetAndRecalc(ref _supportChairBarDiameter_mm, value);
    }

    public double SupportChairBottomOffset_mm
    {
        get => _supportChairBottomOffset_mm;
        set => SetAndRecalc(ref _supportChairBottomOffset_mm, value);
    }

    public double SupportChairTopCover_mm
    {
        get => _supportChairTopCover_mm;
        set => SetAndRecalc(ref _supportChairTopCover_mm, value);
    }

    public double SupportChairTopFlatDimD_mm
    {
        get => _supportChairTopFlatDimD_mm;
        set => SetAndRecalc(ref _supportChairTopFlatDimD_mm, value);
    }

    public string SupportChairHookTypeName
    {
        get => _supportChairHookTypeName;
        set => SetAndRecalc(ref _supportChairHookTypeName, value ?? string.Empty);
    }

    public ChairRowViewModel? SelectedChairRow
    {
        get => _selectedChairRow;
        set
        {
            if (SetField(ref _selectedChairRow, value))
                PilecapRelayCommand.RaiseCanExecuteChanged();
        }
    }

    // Naming
    public string CommentTagPrefix
    {
        get => _commentTagPrefix;
        set => SetField(ref _commentTagPrefix, value ?? string.Empty);
    }

    public bool ReplaceExistingBuilderBars
    {
        get => _replaceExistingBuilderBars;
        set => SetField(ref _replaceExistingBuilderBars, value);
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

    private bool _create3DColorFilters = true;
    public bool Create3DColorFilters
    {
        get => _create3DColorFilters;
        set => SetField(ref _create3DColorFilters, value);
    }

    // Live output
    public PilecapPlan? CurrentPlan
    {
        get => _currentPlan;
        private set => SetField(ref _currentPlan, value);
    }

    public int TotalSets
    {
        get => _totalSets;
        private set => SetField(ref _totalSets, value);
    }

    public int TotalBars
    {
        get => _totalBars;
        private set => SetField(ref _totalBars, value);
    }

    public string TotalSummaryText
    {
        get => _totalSummaryText;
        private set => SetField(ref _totalSummaryText, value);
    }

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

    public PilecapRebarConfig BuildFinalConfig()
    {
        return new PilecapRebarConfig
        {
            PresetName = string.IsNullOrWhiteSpace(PresetName) ? "HBR2-Pilecap-P147S" : PresetName.Trim(),
            UseHostCovers = UseHostCovers,
            CoverTop_mm = CoverTop_mm,
            CoverBot_mm = CoverBot_mm,
            CoverSide_mm = CoverSide_mm,
            AutoTransferMissingStandards = AutoTransferMissingStandards,
            StandardTemplateRvtPath = StandardTemplateRvtPath,
            TopTransversal = new TopTransversalConfig
            {
                Enabled = TopTransversalEnabled,
                BarTypeName = TopTransversalBarTypeName,
                ShapeName = TopTransversalShapeName,
                BarDiameter_mm = TopTransversalBarDiameter_mm,
                Spacing_mm = TopTransversalSpacing_mm
            },
            TopLongitudinal = new TopLongitudinalConfig
            {
                Enabled = TopLongitudinalEnabled,
                SegmentABarTypeName = TopLongitudinalSegmentABarTypeName,
                SegmentBBarTypeName = TopLongitudinalSegmentBBarTypeName,
                ShapeName = TopLongitudinalShapeName,
                UnsplicedShapeName = TopLongitudinalUnsplicedShapeName,
                BarDiameter_mm = TopLongitudinalBarDiameter_mm,
                Spacing_mm = TopLongitudinalSpacing_mm,
                AutoSpliceIfExceedsMaxBarLength = TopLongitudinalAutoSplice,
                MaxBarLength_mm = TopLongitudinalMaxBarLength_mm,
                LapLength_mm = TopLongitudinalLapLength_mm,
                ShortSegmentOuterLength_mm = TopLongitudinalShortSegmentOuterLength_mm
            },
            BottomLongitudinal = new BottomLongitudinalConfig
            {
                Enabled = BottomLongitudinalEnabled,
                StraightBarTypeName = BottomLongitudinalStraightBarTypeName,
                StraightShapeName = BottomLongitudinalStraightShapeName,
                ShortSpliceBarTypeName = BottomLongitudinalShortSpliceBarTypeName,
                LongSpliceBarTypeName = BottomLongitudinalLongSpliceBarTypeName,
                SpliceShapeName = BottomLongitudinalSpliceShapeName,
                BarDiameter_mm = BottomLongitudinalBarDiameter_mm,
                Spacing_mm = BottomLongitudinalSpacing_mm,
                VerticalLegHeightFromBottom_mm = BottomLongitudinalVerticalLegHeightFromBottom_mm,
                SpliceShortOuterLength_mm = BottomLongitudinalSpliceShortOuterLength_mm,
                SpliceLongOuterLength_mm = BottomLongitudinalSpliceLongOuterLength_mm,
                AutoSpliceFallback = BottomLongitudinalAutoSpliceFallback,
                MaxBarLength_mm = BottomLongitudinalMaxBarLength_mm,
                LapLength_mm = BottomLongitudinalLapLength_mm
            },
            BottomTransversal = new BottomTransversalConfig
            {
                Enabled = BottomTransversalEnabled,
                BarTypeName = BottomTransversalBarTypeName,
                ShapeName = BottomTransversalShapeName,
                BarDiameter_mm = BottomTransversalBarDiameter_mm,
                Spacing_mm = BottomTransversalSpacing_mm,
                LegTotalDim_mm = BottomTransversalLegTotalDim_mm
            },
            SideSkin = new SideSkinConfig
            {
                Enabled = SideSkinEnabled,
                EndBarTypeName = SideSkinEndBarTypeName,
                EndShapeName = SideSkinEndShapeName,
                SideBarTypeName = SideSkinSideBarTypeName,
                SideShapeName = SideSkinSideShapeName,
                BarDiameter_mm = SideSkinBarDiameter_mm,
                CountPerFace = SideSkinCountPerFace,
                C5YInsetFromOuterFace_mm = SideSkinC5YInsetFromOuterFace_mm,
                C5LegIntoSpan_mm = SideSkinC5LegIntoSpan_mm,
                C5ZBottom_mm = SideSkinC5ZBottom_mm,
                C5ZTop_mm = SideSkinC5ZTop_mm,
                C5aOverlapWithC5_mm = SideSkinC5aOverlapWithC5_mm,
                C5aZBottom_mm = SideSkinC5aZBottom_mm,
                C5aZTop_mm = SideSkinC5aZTop_mm
            },
            ShearTie = new ShearTieConfig
            {
                Enabled = ShearTieEnabled,
                BarTypeName = ShearTieBarTypeName,
                ShapeName = ShearTieShapeName,
                BarDiameter_mm = ShearTieBarDiameter_mm,
                SpacingX_mm = ShearTieSpacingX_mm,
                SpacingY_mm = ShearTieSpacingY_mm,
                RowEdgeMargin_mm = ShearTieRowEdgeMargin_mm,
                StartHookTypeName = ShearTieStartHookTypeName,
                EndHookTypeName = ShearTieEndHookTypeName,
                AutoCutoutAroundPilesAndPier = ShearTieAutoCutoutAroundPilesAndPier,
                PileClearance_mm = ShearTiePileClearance_mm,
                PierClearance_mm = ShearTiePierClearance_mm,
                ExcludeBeyondOuterPiles = ShearTieExcludeBeyondOuterPiles
            },
            SupportChair = new SupportChairConfig
            {
                Enabled = SupportChairEnabled,
                BarTypeName = SupportChairBarTypeName,
                ShapeName = SupportChairShapeName,
                BarDiameter_mm = SupportChairBarDiameter_mm,
                BottomOffset_mm = SupportChairBottomOffset_mm,
                TopCover_mm = SupportChairTopCover_mm,
                TopFlatDimD_mm = SupportChairTopFlatDimD_mm,
                HookTypeName = SupportChairHookTypeName,
                Rows = ChairRows.Select(r => r.ToConfig()).ToList()
            },
            Naming = new PilecapNamingConfig
            {
                CommentTagPrefix = CommentTagPrefix,
                ReplaceExistingBuilderBars = ReplaceExistingBuilderBars,
                ScheduleMark = ScheduleMark,
                SetPartitionFromHostName = SetPartitionFromHostName,
                SetUnobscuredInActive3D = SetUnobscuredInActive3D,
                Create3DColorFilters = Create3DColorFilters
            },
            MarkConfigs = MarkConfigItemViewModel.ToDictionary(MarkConfigItems)
        };
    }

    public void ApplyConfig(PilecapRebarConfig source)
    {
        PilecapRebarConfig cfg = (source ?? PilecapRebarConfig.CreateHbr2P147SDefault()).Clone();
        _isLoading = true;
        try
        {
            PresetName = cfg.PresetName;
            if (PresetNames.Contains(cfg.PresetName))
                SelectedPresetName = cfg.PresetName;

            UseHostCovers = cfg.UseHostCovers;
            CoverTop_mm = cfg.CoverTop_mm;
            CoverBot_mm = cfg.CoverBot_mm;
            CoverSide_mm = cfg.CoverSide_mm;
            AutoTransferMissingStandards = cfg.AutoTransferMissingStandards;
            StandardTemplateRvtPath = cfg.StandardTemplateRvtPath;

            // C1
            TopTransversalEnabled = cfg.TopTransversal.Enabled;
            TopTransversalBarTypeName = cfg.TopTransversal.BarTypeName;
            TopTransversalShapeName = cfg.TopTransversal.ShapeName;
            TopTransversalBarDiameter_mm = cfg.TopTransversal.BarDiameter_mm;
            TopTransversalSpacing_mm = cfg.TopTransversal.Spacing_mm;

            // C2
            TopLongitudinalEnabled = cfg.TopLongitudinal.Enabled;
            TopLongitudinalSegmentABarTypeName = cfg.TopLongitudinal.SegmentABarTypeName;
            TopLongitudinalSegmentBBarTypeName = cfg.TopLongitudinal.SegmentBBarTypeName;
            TopLongitudinalShapeName = cfg.TopLongitudinal.ShapeName;
            TopLongitudinalUnsplicedShapeName = cfg.TopLongitudinal.UnsplicedShapeName;
            TopLongitudinalBarDiameter_mm = cfg.TopLongitudinal.BarDiameter_mm;
            TopLongitudinalSpacing_mm = cfg.TopLongitudinal.Spacing_mm;
            TopLongitudinalAutoSplice = cfg.TopLongitudinal.AutoSpliceIfExceedsMaxBarLength;
            TopLongitudinalMaxBarLength_mm = cfg.TopLongitudinal.MaxBarLength_mm;
            TopLongitudinalLapLength_mm = cfg.TopLongitudinal.LapLength_mm;
            TopLongitudinalShortSegmentOuterLength_mm = cfg.TopLongitudinal.ShortSegmentOuterLength_mm;

            // C3
            BottomLongitudinalEnabled = cfg.BottomLongitudinal.Enabled;
            BottomLongitudinalStraightBarTypeName = cfg.BottomLongitudinal.StraightBarTypeName;
            BottomLongitudinalStraightShapeName = cfg.BottomLongitudinal.StraightShapeName;
            BottomLongitudinalShortSpliceBarTypeName = cfg.BottomLongitudinal.ShortSpliceBarTypeName;
            BottomLongitudinalLongSpliceBarTypeName = cfg.BottomLongitudinal.LongSpliceBarTypeName;
            BottomLongitudinalSpliceShapeName = cfg.BottomLongitudinal.SpliceShapeName;
            BottomLongitudinalBarDiameter_mm = cfg.BottomLongitudinal.BarDiameter_mm;
            BottomLongitudinalSpacing_mm = cfg.BottomLongitudinal.Spacing_mm;
            BottomLongitudinalVerticalLegHeightFromBottom_mm = cfg.BottomLongitudinal.VerticalLegHeightFromBottom_mm;
            BottomLongitudinalSpliceShortOuterLength_mm = cfg.BottomLongitudinal.SpliceShortOuterLength_mm;
            BottomLongitudinalSpliceLongOuterLength_mm = cfg.BottomLongitudinal.SpliceLongOuterLength_mm;
            BottomLongitudinalAutoSpliceFallback = cfg.BottomLongitudinal.AutoSpliceFallback;
            BottomLongitudinalMaxBarLength_mm = cfg.BottomLongitudinal.MaxBarLength_mm;
            BottomLongitudinalLapLength_mm = cfg.BottomLongitudinal.LapLength_mm;

            // C4
            BottomTransversalEnabled = cfg.BottomTransversal.Enabled;
            BottomTransversalBarTypeName = cfg.BottomTransversal.BarTypeName;
            BottomTransversalShapeName = cfg.BottomTransversal.ShapeName;
            BottomTransversalBarDiameter_mm = cfg.BottomTransversal.BarDiameter_mm;
            BottomTransversalSpacing_mm = cfg.BottomTransversal.Spacing_mm;
            BottomTransversalLegTotalDim_mm = cfg.BottomTransversal.LegTotalDim_mm;

            // C5 / C5a
            SideSkinEnabled = cfg.SideSkin.Enabled;
            SideSkinEndBarTypeName = cfg.SideSkin.EndBarTypeName;
            SideSkinEndShapeName = cfg.SideSkin.EndShapeName;
            SideSkinSideBarTypeName = cfg.SideSkin.SideBarTypeName;
            SideSkinSideShapeName = cfg.SideSkin.SideShapeName;
            SideSkinBarDiameter_mm = cfg.SideSkin.BarDiameter_mm;
            SideSkinCountPerFace = cfg.SideSkin.CountPerFace;
            SideSkinC5YInsetFromOuterFace_mm = cfg.SideSkin.C5YInsetFromOuterFace_mm;
            SideSkinC5LegIntoSpan_mm = cfg.SideSkin.C5LegIntoSpan_mm;
            SideSkinC5ZBottom_mm = cfg.SideSkin.C5ZBottom_mm;
            SideSkinC5ZTop_mm = cfg.SideSkin.C5ZTop_mm;
            SideSkinC5aOverlapWithC5_mm = cfg.SideSkin.C5aOverlapWithC5_mm;
            SideSkinC5aZBottom_mm = cfg.SideSkin.C5aZBottom_mm;
            SideSkinC5aZTop_mm = cfg.SideSkin.C5aZTop_mm;

            // C6
            ShearTieEnabled = cfg.ShearTie.Enabled;
            ShearTieBarTypeName = cfg.ShearTie.BarTypeName;
            ShearTieShapeName = cfg.ShearTie.ShapeName;
            ShearTieBarDiameter_mm = cfg.ShearTie.BarDiameter_mm;
            ShearTieSpacingX_mm = cfg.ShearTie.SpacingX_mm;
            ShearTieSpacingY_mm = cfg.ShearTie.SpacingY_mm;
            ShearTieRowEdgeMargin_mm = cfg.ShearTie.RowEdgeMargin_mm;
            ShearTieStartHookTypeName = cfg.ShearTie.StartHookTypeName;
            ShearTieEndHookTypeName = cfg.ShearTie.EndHookTypeName;
            ShearTieAutoCutoutAroundPilesAndPier = cfg.ShearTie.AutoCutoutAroundPilesAndPier;
            ShearTiePileClearance_mm = cfg.ShearTie.PileClearance_mm;
            ShearTiePierClearance_mm = cfg.ShearTie.PierClearance_mm;
            ShearTieExcludeBeyondOuterPiles = cfg.ShearTie.ExcludeBeyondOuterPiles;

            // C7
            SupportChairEnabled = cfg.SupportChair.Enabled;
            SupportChairBarTypeName = cfg.SupportChair.BarTypeName;
            SupportChairShapeName = cfg.SupportChair.ShapeName;
            SupportChairBarDiameter_mm = cfg.SupportChair.BarDiameter_mm;
            SupportChairBottomOffset_mm = cfg.SupportChair.BottomOffset_mm;
            SupportChairTopCover_mm = cfg.SupportChair.TopCover_mm;
            SupportChairTopFlatDimD_mm = cfg.SupportChair.TopFlatDimD_mm;
            SupportChairHookTypeName = cfg.SupportChair.HookTypeName;

            ChairRows.Clear();
            foreach (ChairRowConfig row in cfg.SupportChair.Rows)
                ChairRows.Add(new ChairRowViewModel(row, RecalculatePlan));
            SelectedChairRow = ChairRows.FirstOrDefault();

            // Naming
            CommentTagPrefix = cfg.Naming.CommentTagPrefix;
            ReplaceExistingBuilderBars = cfg.Naming.ReplaceExistingBuilderBars;
            ScheduleMark = cfg.Naming.ScheduleMark;
            SetPartitionFromHostName = cfg.Naming.SetPartitionFromHostName;
            SetUnobscuredInActive3D = cfg.Naming.SetUnobscuredInActive3D;
            Create3DColorFilters = cfg.Naming.Create3DColorFilters;

            MarkConfigItemViewModel.LoadInto(MarkConfigItems, cfg.MarkConfigs, PilecapRebarConfig.CreateDefaultMarkConfigs(), RecalculatePlan);
        }
        finally
        {
            _isLoading = false;
        }

        NotifyHostSummaryChanged();
        RecalculatePlan();
    }

    public void LoadPreset()
    {
        if (string.IsNullOrWhiteSpace(SelectedPresetName)) return;
        try
        {
            PilecapRebarConfig loaded = _presetService.LoadPreset(SelectedPresetName);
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
            PilecapRebarConfig config = BuildFinalConfig();
            _presetService.SavePreset(config);
            RefreshPresetList();
            SelectedPresetName = config.PresetName;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Gagal menyimpan preset: {ex.Message}", "Preset Error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    public void ResetDefault()
    {
        ApplyConfig(PilecapRebarConfig.CreateHbr2P147SDefault());
    }

    private void ExecuteAddChairRow()
    {
        var item = new ChairRowViewModel(RecalculatePlan)
        {
            Name = $"Baris-{ChairRows.Count + 1}",
            YCenter_mm = 0.0,
            XSpan_mm = Math.Max(600.0, SelectedPreviewHost.WidthX_mm - 2400.0),
            Count = 2
        };
        ChairRows.Add(item);
        SelectedChairRow = item;
        RecalculatePlan();
    }

    private void ExecuteRemoveChairRow()
    {
        if (SelectedChairRow is null) return;
        ChairRows.Remove(SelectedChairRow);
        SelectedChairRow = ChairRows.LastOrDefault();
        RecalculatePlan();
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

    private void NotifyHostSummaryChanged()
    {
        OnPropertyChanged(nameof(HostCountText));
        OnPropertyChanged(nameof(HostSummaryBadgeText));
        OnPropertyChanged(nameof(HostDimensionsText));
        OnPropertyChanged(nameof(LeanConcreteText));
        OnPropertyChanged(nameof(DetectedPilesSummaryText));
        OnPropertyChanged(nameof(DetectedPierSummaryText));
        OnPropertyChanged(nameof(HostCoverSummaryText));
    }

    private void RecalculatePlan()
    {
        if (_isLoading) return;

        try
        {
            PilecapRebarConfig config = BuildFinalConfig();
            PilecapPlan plan = PilecapLayoutCalculator.Calculate(SelectedPreviewHost, config);
            CurrentPlan = plan;

            TotalSets = plan.TotalSets;
            TotalBars = plan.TotalBars;
            TotalSummaryText = $"{plan.TotalSets} set / {plan.TotalBars.ToString("N0", IdCulture)} btg";

            RebuildBreakdown(plan);

            Warnings.Clear();
            foreach (string warning in plan.Warnings)
                Warnings.Add(warning);
            HasWarnings = Warnings.Count > 0;
            WarningsText = HasWarnings ? string.Join(Environment.NewLine, Warnings) : string.Empty;
        }
        catch (Exception ex)
        {
            Warnings.Clear();
            Warnings.Add($"Parameter tidak valid: {ex.Message}");
            HasWarnings = true;
            WarningsText = $"Parameter tidak valid: {ex.Message}";
        }
    }

    private void RebuildBreakdown(PilecapPlan plan)
    {
        BreakdownRows.Clear();

        var orderedGroups = new List<(string Key, string Label, string BarType)>();
        var setCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var barCounts = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (PilecapBarSetPlan set in plan.BarSets)
        {
            (string groupKey, string label) = ClassifyRole(set.Role);
            string compositeKey = $"{groupKey}|{set.BarTypeName}";

            if (!setCounts.ContainsKey(compositeKey))
            {
                orderedGroups.Add((compositeKey, label, set.BarTypeName));
                setCounts[compositeKey] = 0;
                barCounts[compositeKey] = 0;
            }

            setCounts[compositeKey]++;
            barCounts[compositeKey] += set.ActiveBarCount;
        }

        foreach ((string key, string label, string barType) in orderedGroups)
        {
            int bars = barCounts[key];
            BreakdownRows.Add(new BreakdownRow
            {
                Role = label,
                BarType = barType,
                Sets = setCounts[key],
                Bars = bars,
                BarsDisplay = bars.ToString("N0", IdCulture)
            });
        }
    }

    private static (string Key, string Label) ClassifyRole(string role)
    {
        if (role.StartsWith("TopTransversal", StringComparison.OrdinalIgnoreCase))
            return ("C1", "Atas Transversal");
        if (role.Equals("TopLongitudinal-Long", StringComparison.OrdinalIgnoreCase))
            return ("C2a", "Atas Long. Panjang");
        if (role.Equals("TopLongitudinal-Short", StringComparison.OrdinalIgnoreCase))
            return ("C2b", "Atas Long. Pendek");
        if (role.StartsWith("TopLongitudinal", StringComparison.OrdinalIgnoreCase))
            return ("C2", "Atas Longitudinal");
        if (role.Equals("BottomLongitudinal-Straight", StringComparison.OrdinalIgnoreCase))
            return ("C3a", "Bawah Long. Lurus");
        if (role.Equals("BottomLongitudinal-ShortSplice", StringComparison.OrdinalIgnoreCase))
            return ("C3b", "Bawah Long. Splice Pendek");
        if (role.Equals("BottomLongitudinal-LongSplice", StringComparison.OrdinalIgnoreCase))
            return ("C3c", "Bawah Long. Splice Panjang");
        if (role.StartsWith("BottomTransversal", StringComparison.OrdinalIgnoreCase))
            return ("C4", "Bawah Transversal");
        if (role.StartsWith("SideSkin-End", StringComparison.OrdinalIgnoreCase))
            return ("C5", "Pinggang Ujung (U-Bar)");
        if (role.StartsWith("SideSkin-Side", StringComparison.OrdinalIgnoreCase))
            return ("C5a", "Pinggang Sisi (Lurus)");
        if (role.StartsWith("ShearTie", StringComparison.OrdinalIgnoreCase))
            return ("C6", "Tulangan Geser (Tie)");
        if (role.StartsWith("SupportChair", StringComparison.OrdinalIgnoreCase))
            return ("C7", "Cakar Ayam (Chair)");

        return (role, role);
    }

    private static List<string> MergeNames(IEnumerable<string>? primary, IEnumerable<string> defaults)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();

        if (primary is not null)
        {
            foreach (string item in primary)
            {
                if (!string.IsNullOrWhiteSpace(item) && seen.Add(item))
                    result.Add(item);
            }
        }

        foreach (string item in defaults)
        {
            if (!string.IsNullOrWhiteSpace(item) && seen.Add(item))
                result.Add(item);
        }

        return result;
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
