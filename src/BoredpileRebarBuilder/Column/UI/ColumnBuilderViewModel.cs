using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using BoredpileRebarBuilder.Column.Core;
using BoredpileRebarBuilder.Column.Models;
using BoredpileRebarBuilder.Column.Services;
using BoredpileRebarBuilder.Models;
using BoredpileRebarBuilder.UI;
using Microsoft.Win32;

namespace BoredpileRebarBuilder.Column.UI;

internal sealed class ColumnRelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    public ColumnRelayCommand(Action execute, Func<bool>? canExecute = null)
        : this(_ => execute(), canExecute is null ? null : _ => canExecute())
    {
    }

    public ColumnRelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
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

public sealed class ColumnBreakdownRow
{
    public string Role { get; init; } = string.Empty;
    public string BarType { get; init; } = string.Empty;
    public int Sets { get; init; }
    public int Bars { get; init; }
    public string BarsDisplay { get; init; } = string.Empty;
}

public sealed class ColumnBuilderViewModel : INotifyPropertyChanged
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");

    private static readonly string[] DefaultBarTypes =
    {
        "P1a", "P1a-1", "P1a-2", "P1b", "P1b-1", "P1b-2", "P2a", "P3", "P4", "P5"
    };

    private static readonly string[] DefaultShapes =
    {
        "M_00", "M_17A", "M_T9", "Rebar Shape 10"
    };

    private static readonly string[] DefaultHooks =
    {
        "Stirrup/Tie Seismic - 135 deg.",
        "Stirrup/Tie - 90 deg.",
        "Standard - 90 deg.",
        "Standard - 180 deg."
    };

    private readonly ColumnPresetService _presetService = new();
    private bool _isLoading;

    private ColumnGeometryInfo _selectedPreviewHost;
    private string _presetName = "HBR2-Column-P147S";
    private string? _selectedPresetName;

    // Covers
    private bool _useHostCovers = true;
    private double _coverSide_mm = 50.0;
    private double _coverTop_mm = 50.0;
    private double _coverBot_mm = 50.0;

    // Longitudinal
    private bool _longitudinalEnabled = true;
    private double _longitudinalBarDiameter_mm = 32.3;
    private string _starterShapeName = "M_17A";
    private string _straightShapeName = "M_00";
    private string _longFaceBarTypeName = "P2a";
    private double _longFaceSpacing_mm = 100.0;
    private string _shortFacePosYTier1 = "P1a";
    private string _shortFacePosYTier2 = "P1a-1";
    private string _shortFacePosYTier3 = "P1a-2";
    private string _shortFaceNegYTier1 = "P1b";
    private string _shortFaceNegYTier2 = "P1b-1";
    private string _shortFaceNegYTier3 = "P1b-2";
    private double _shortFaceSpacing_mm = 105.0;
    private double _bottomEmbedmentLong_mm = 2361.2;
    private double _bottomEmbedmentShort_mm = 2342.5;
    private double _bottomFootOuterLength_mm = 500.0;
    private double _starterTopZ_mm = 1615.0;
    private double _midTierLength_mm = 12039.5;
    private double _lapLength_mm = 1615.0;
    private double _topProtrusionAboveColumn_mm = 2400.0;
    private double _maxStockLength_mm = 12050.0;
    private double _contactSpliceShift_mm = 32.3;
    private bool _useDetectedPilecapForEmbedment;
    private double _pilecapBottomClearance_mm = 138.8;
    private bool _useDetectedPierheadForTop;
    private double _pierheadTopClearance_mm = 100.0;

    // Transverse shared
    private double _transverseBarDiameter_mm = 19.0;
    private double _bottomZoneStartZ_mm = -2318.0;
    private double _bottomZoneTopZ_mm = 3000.0;
    private double _upperZoneStartZ_mm = 3200.0;
    private double _upperZoneTopZOffsetFromMainTop_mm = 0.0;

    // Bottom zone (@100)
    private bool _bottomZoneEnabled = true;
    private double _bottomZoneSpacing_mm = 100.0;
    private bool _bottomHoopEnabled = true;
    private string _bottomHoopBarTypeName = "P3";
    private string _bottomHoopShapeName = "Rebar Shape 10";
    private double _bottomHoopLegOuterLength_mm = 1500.0;
    private string _bottomHoopHookTypeName = "Stirrup/Tie Seismic - 135 deg.";
    private bool _bottomCrossTieYEnabled = true;
    private string _bottomCrossTieYBarTypeName = "P4";
    private string _bottomCrossTieYShapeName = "M_T9";
    private int _bottomCrossTieYCount = 8;
    private bool _bottomCrossTieXEnabled = true;
    private string _bottomCrossTieXBarTypeName = "P5";
    private string _bottomCrossTieXShapeName = "M_T9";
    private int _bottomCrossTieXCount = 8;
    private string _bottomCrossTieStartHookTypeName = "Stirrup/Tie Seismic - 135 deg.";
    private string _bottomCrossTieEndHookTypeName = "Stirrup/Tie - 90 deg.";
    private bool _bottomOverrideCrossTieHookLengths = true;
    private double _bottomCrossTieStartHookLength_mm = 335.0;
    private double _bottomCrossTieEndHookLength_mm = 250.0;

    // Upper zone (@200)
    private bool _upperZoneEnabled = true;
    private double _upperZoneSpacing_mm = 200.0;
    private bool _upperHoopEnabled = true;
    private string _upperHoopBarTypeName = "P3";
    private string _upperHoopShapeName = "Rebar Shape 10";
    private double _upperHoopLegOuterLength_mm = 1500.0;
    private string _upperHoopHookTypeName = "Stirrup/Tie Seismic - 135 deg.";
    private bool _upperCrossTieYEnabled = true;
    private string _upperCrossTieYBarTypeName = "P4";
    private string _upperCrossTieYShapeName = "M_T9";
    private int _upperCrossTieYCount = 8;
    private bool _upperCrossTieXEnabled = true;
    private string _upperCrossTieXBarTypeName = "P5";
    private string _upperCrossTieXShapeName = "M_T9";
    private int _upperCrossTieXCount = 8;
    private string _upperCrossTieStartHookTypeName = "Stirrup/Tie Seismic - 135 deg.";
    private string _upperCrossTieEndHookTypeName = "Stirrup/Tie - 90 deg.";
    private bool _upperOverrideCrossTieHookLengths = true;
    private double _upperCrossTieStartHookLength_mm = 335.0;
    private double _upperCrossTieEndHookLength_mm = 250.0;

    // Naming
    private string _commentTagPrefix = "ColBuilder:";
    private bool _replaceExistingBuilderBars = true;
    private string _scheduleMark = "3";
    private bool _setPartitionFromHostName = true;
    private bool _setUnobscuredInActive3D = true;

    // Live output
    private ColumnPlan? _currentPlan;
    private int _totalSets;
    private int _totalBars;
    private string _totalSummaryText = "0 set / 0 btg";
    private string _warningsText = string.Empty;
    private bool _hasWarnings;

    public ColumnBuilderViewModel(
        IReadOnlyList<ColumnGeometryInfo> columns,
        DocumentRebarCatalog catalog,
        ColumnRebarConfig initialConfig)
    {
        var hostList = columns is { Count: > 0 }
            ? columns
            : new[] { ColumnGeometryInfo.CreateHbr2P147SSample() };

        SelectedHosts = new ObservableCollection<ColumnGeometryInfo>(hostList);
        _selectedPreviewHost = SelectedHosts[0];

        DocumentRebarCatalog sourceCatalog = catalog ?? new DocumentRebarCatalog();
        BarTypeNames = new ObservableCollection<string>(MergeNames(sourceCatalog.BarTypeNames, DefaultBarTypes));
        ShapeNames = new ObservableCollection<string>(MergeNames(sourceCatalog.ShapeNames, DefaultShapes));
        HookTypeNames = new ObservableCollection<string>(MergeNames(sourceCatalog.HookTypeNames, DefaultHooks));

        PresetNames = new ObservableCollection<string>();
        BreakdownRows = new ObservableCollection<ColumnBreakdownRow>();
        TypeBreakdownRows = new ObservableCollection<ColumnBreakdownRow>();
        Warnings = new ObservableCollection<string>();
        MarkConfigItems = new ObservableCollection<MarkConfigItemViewModel>();

        LoadPresetCommand = new ColumnRelayCommand(LoadPreset, () => !string.IsNullOrWhiteSpace(SelectedPresetName));
        SavePresetCommand = new ColumnRelayCommand(SavePreset, () => !string.IsNullOrWhiteSpace(PresetName));
        ResetDefaultCommand = new ColumnRelayCommand(ResetDefault);
        ExportPresetCommand = new ColumnRelayCommand(ExportPreset);
        ImportPresetCommand = new ColumnRelayCommand(ImportPreset);
        BrowseTemplateRvtCommand = new ColumnRelayCommand(ExecuteBrowseTemplateRvt);
        EnableAllMarksCommand = new ColumnRelayCommand(() => { foreach (var m in MarkConfigItems) m.Enabled = true; });
        ResetMarkConfigsCommand = new ColumnRelayCommand(() =>
        {
            MarkConfigItemViewModel.LoadInto(MarkConfigItems, null, ColumnRebarConfig.CreateDefaultMarkConfigs(), RecalculatePlan);
            RecalculatePlan();
        });

        RefreshPresetList();
        ApplyConfig(initialConfig ?? ColumnRebarConfig.CreateHbr2P147SDefault());
    }

    public ObservableCollection<ColumnGeometryInfo> SelectedHosts { get; }
    public ObservableCollection<string> PresetNames { get; }
    public ObservableCollection<string> BarTypeNames { get; }
    public ObservableCollection<string> ShapeNames { get; }
    public ObservableCollection<string> HookTypeNames { get; }
    public ObservableCollection<ColumnBreakdownRow> BreakdownRows { get; }
    public ObservableCollection<ColumnBreakdownRow> TypeBreakdownRows { get; }
    public ObservableCollection<string> Warnings { get; }
    public ObservableCollection<MarkConfigItemViewModel> MarkConfigItems { get; }

    public ICommand LoadPresetCommand { get; }
    public ICommand SavePresetCommand { get; }
    public ICommand ResetDefaultCommand { get; }
    public ICommand BrowseTemplateRvtCommand { get; }
    public ICommand ExportPresetCommand { get; }
    public ICommand ImportPresetCommand { get; }
    public ICommand EnableAllMarksCommand { get; }
    public ICommand ResetMarkConfigsCommand { get; }

    public ColumnGeometryInfo SelectedPreviewHost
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
            ? $"1 kolom/pier terpilih ({SelectedPreviewHost.HostName})"
            : $"{SelectedHosts.Count} kolom/pier terpilih";

    public string HostSummaryBadgeText =>
        $"{SelectedHosts.Count} Host  |  {SelectedPreviewHost.HostName}: " +
        $"{SelectedPreviewHost.WidthX_mm.ToString("N0", IdCulture)}×{SelectedPreviewHost.LengthY_mm.ToString("N0", IdCulture)}×{SelectedPreviewHost.HeightZ_mm.ToString("N0", IdCulture)} mm";

    public string HostDimensionsText =>
        $"{SelectedPreviewHost.WidthX_mm.ToString("N0", IdCulture)} × " +
        $"{SelectedPreviewHost.LengthY_mm.ToString("N0", IdCulture)} × " +
        $"{SelectedPreviewHost.HeightZ_mm.ToString("N0", IdCulture)} mm";

    public string HostCornerRadiusText =>
        SelectedPreviewHost.CornerRadius_mm > 1.0
            ? $"R = {SelectedPreviewHost.CornerRadius_mm.ToString("N0", IdCulture)} mm (Rounded)"
            : "0 mm (Persegi Tajam)";

    public string HostCoverSummaryText =>
        $"Sisi {SelectedPreviewHost.CoverSide_mm:N0} / Top {SelectedPreviewHost.CoverTop_mm:N0} / Bot {SelectedPreviewHost.CoverBot_mm:N0} mm";

    public string DetectedPilecapText =>
        SelectedPreviewHost.HasPilecapBelow
            ? $"{SelectedPreviewHost.DetectedPilecapName} (H = {SelectedPreviewHost.DetectedPilecapDepth_mm.ToString("N0", IdCulture)} mm)"
            : "Tidak terdeteksi";

    public string DetectedPierheadText =>
        SelectedPreviewHost.HasPierheadAbove
            ? $"{SelectedPreviewHost.DetectedPierheadName} (H = {SelectedPreviewHost.DetectedPierheadHeight_mm.ToString("N0", IdCulture)} mm)"
            : "Tidak terdeteksi";

    public string PresetName
    {
        get => _presetName;
        set
        {
            if (SetField(ref _presetName, value ?? string.Empty))
                ColumnRelayCommand.RaiseCanExecuteChanged();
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
                ColumnRelayCommand.RaiseCanExecuteChanged();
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
        var dialog = new OpenFileDialog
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

    public double CoverSide_mm
    {
        get => _coverSide_mm;
        set => SetAndRecalc(ref _coverSide_mm, value);
    }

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

    // Longitudinal
    public bool LongitudinalEnabled
    {
        get => _longitudinalEnabled;
        set => SetAndRecalc(ref _longitudinalEnabled, value);
    }

    public double LongitudinalBarDiameter_mm
    {
        get => _longitudinalBarDiameter_mm;
        set => SetAndRecalc(ref _longitudinalBarDiameter_mm, value);
    }

    public string StarterShapeName
    {
        get => _starterShapeName;
        set => SetAndRecalc(ref _starterShapeName, value ?? string.Empty);
    }

    public string StraightShapeName
    {
        get => _straightShapeName;
        set => SetAndRecalc(ref _straightShapeName, value ?? string.Empty);
    }

    public string LongFaceBarTypeName
    {
        get => _longFaceBarTypeName;
        set => SetAndRecalc(ref _longFaceBarTypeName, value ?? string.Empty);
    }

    public double LongFaceSpacing_mm
    {
        get => _longFaceSpacing_mm;
        set => SetAndRecalc(ref _longFaceSpacing_mm, value);
    }

    public string ShortFacePosYTier1
    {
        get => _shortFacePosYTier1;
        set => SetAndRecalc(ref _shortFacePosYTier1, value ?? string.Empty);
    }

    public string ShortFacePosYTier2
    {
        get => _shortFacePosYTier2;
        set => SetAndRecalc(ref _shortFacePosYTier2, value ?? string.Empty);
    }

    public string ShortFacePosYTier3
    {
        get => _shortFacePosYTier3;
        set => SetAndRecalc(ref _shortFacePosYTier3, value ?? string.Empty);
    }

    public string ShortFaceNegYTier1
    {
        get => _shortFaceNegYTier1;
        set => SetAndRecalc(ref _shortFaceNegYTier1, value ?? string.Empty);
    }

    public string ShortFaceNegYTier2
    {
        get => _shortFaceNegYTier2;
        set => SetAndRecalc(ref _shortFaceNegYTier2, value ?? string.Empty);
    }

    public string ShortFaceNegYTier3
    {
        get => _shortFaceNegYTier3;
        set => SetAndRecalc(ref _shortFaceNegYTier3, value ?? string.Empty);
    }

    public double ShortFaceSpacing_mm
    {
        get => _shortFaceSpacing_mm;
        set => SetAndRecalc(ref _shortFaceSpacing_mm, value);
    }

    public double BottomEmbedmentLong_mm
    {
        get => _bottomEmbedmentLong_mm;
        set => SetAndRecalc(ref _bottomEmbedmentLong_mm, value);
    }

    public double BottomEmbedmentShort_mm
    {
        get => _bottomEmbedmentShort_mm;
        set => SetAndRecalc(ref _bottomEmbedmentShort_mm, value);
    }

    public double BottomFootOuterLength_mm
    {
        get => _bottomFootOuterLength_mm;
        set => SetAndRecalc(ref _bottomFootOuterLength_mm, value);
    }

    public double StarterTopZ_mm
    {
        get => _starterTopZ_mm;
        set => SetAndRecalc(ref _starterTopZ_mm, value);
    }

    public double MidTierLength_mm
    {
        get => _midTierLength_mm;
        set => SetAndRecalc(ref _midTierLength_mm, value);
    }

    public double LapLength_mm
    {
        get => _lapLength_mm;
        set => SetAndRecalc(ref _lapLength_mm, value);
    }

    public double TopProtrusionAboveColumn_mm
    {
        get => _topProtrusionAboveColumn_mm;
        set => SetAndRecalc(ref _topProtrusionAboveColumn_mm, value);
    }

    public double MaxStockLength_mm
    {
        get => _maxStockLength_mm;
        set => SetAndRecalc(ref _maxStockLength_mm, value);
    }

    public double ContactSpliceShift_mm
    {
        get => _contactSpliceShift_mm;
        set => SetAndRecalc(ref _contactSpliceShift_mm, value);
    }

    public bool UseDetectedPilecapForEmbedment
    {
        get => _useDetectedPilecapForEmbedment;
        set => SetAndRecalc(ref _useDetectedPilecapForEmbedment, value);
    }

    public double PilecapBottomClearance_mm
    {
        get => _pilecapBottomClearance_mm;
        set => SetAndRecalc(ref _pilecapBottomClearance_mm, value);
    }

    public bool UseDetectedPierheadForTop
    {
        get => _useDetectedPierheadForTop;
        set => SetAndRecalc(ref _useDetectedPierheadForTop, value);
    }

    public double PierheadTopClearance_mm
    {
        get => _pierheadTopClearance_mm;
        set => SetAndRecalc(ref _pierheadTopClearance_mm, value);
    }

    // Transverse Shared
    public double TransverseBarDiameter_mm
    {
        get => _transverseBarDiameter_mm;
        set => SetAndRecalc(ref _transverseBarDiameter_mm, value);
    }

    public double BottomZoneStartZ_mm
    {
        get => _bottomZoneStartZ_mm;
        set => SetAndRecalc(ref _bottomZoneStartZ_mm, value);
    }

    public double BottomZoneTopZ_mm
    {
        get => _bottomZoneTopZ_mm;
        set => SetAndRecalc(ref _bottomZoneTopZ_mm, value);
    }

    public double UpperZoneStartZ_mm
    {
        get => _upperZoneStartZ_mm;
        set => SetAndRecalc(ref _upperZoneStartZ_mm, value);
    }

    public double UpperZoneTopZOffsetFromMainTop_mm
    {
        get => _upperZoneTopZOffsetFromMainTop_mm;
        set => SetAndRecalc(ref _upperZoneTopZOffsetFromMainTop_mm, value);
    }

    // Bottom Zone (@100)
    public bool BottomZoneEnabled
    {
        get => _bottomZoneEnabled;
        set => SetAndRecalc(ref _bottomZoneEnabled, value);
    }

    public double BottomZoneSpacing_mm
    {
        get => _bottomZoneSpacing_mm;
        set => SetAndRecalc(ref _bottomZoneSpacing_mm, value);
    }

    public bool BottomHoopEnabled
    {
        get => _bottomHoopEnabled;
        set => SetAndRecalc(ref _bottomHoopEnabled, value);
    }

    public string BottomHoopBarTypeName
    {
        get => _bottomHoopBarTypeName;
        set => SetAndRecalc(ref _bottomHoopBarTypeName, value ?? string.Empty);
    }

    public string BottomHoopShapeName
    {
        get => _bottomHoopShapeName;
        set => SetAndRecalc(ref _bottomHoopShapeName, value ?? string.Empty);
    }

    public double BottomHoopLegOuterLength_mm
    {
        get => _bottomHoopLegOuterLength_mm;
        set => SetAndRecalc(ref _bottomHoopLegOuterLength_mm, value);
    }

    public string BottomHoopHookTypeName
    {
        get => _bottomHoopHookTypeName;
        set => SetAndRecalc(ref _bottomHoopHookTypeName, value ?? string.Empty);
    }

    public bool BottomCrossTieYEnabled
    {
        get => _bottomCrossTieYEnabled;
        set => SetAndRecalc(ref _bottomCrossTieYEnabled, value);
    }

    public string BottomCrossTieYBarTypeName
    {
        get => _bottomCrossTieYBarTypeName;
        set => SetAndRecalc(ref _bottomCrossTieYBarTypeName, value ?? string.Empty);
    }

    public string BottomCrossTieYShapeName
    {
        get => _bottomCrossTieYShapeName;
        set => SetAndRecalc(ref _bottomCrossTieYShapeName, value ?? string.Empty);
    }

    public int BottomCrossTieYCount
    {
        get => _bottomCrossTieYCount;
        set => SetAndRecalc(ref _bottomCrossTieYCount, value);
    }

    public bool BottomCrossTieXEnabled
    {
        get => _bottomCrossTieXEnabled;
        set => SetAndRecalc(ref _bottomCrossTieXEnabled, value);
    }

    public string BottomCrossTieXBarTypeName
    {
        get => _bottomCrossTieXBarTypeName;
        set => SetAndRecalc(ref _bottomCrossTieXBarTypeName, value ?? string.Empty);
    }

    public string BottomCrossTieXShapeName
    {
        get => _bottomCrossTieXShapeName;
        set => SetAndRecalc(ref _bottomCrossTieXShapeName, value ?? string.Empty);
    }

    public int BottomCrossTieXCount
    {
        get => _bottomCrossTieXCount;
        set => SetAndRecalc(ref _bottomCrossTieXCount, value);
    }

    public string BottomCrossTieStartHookTypeName
    {
        get => _bottomCrossTieStartHookTypeName;
        set => SetAndRecalc(ref _bottomCrossTieStartHookTypeName, value ?? string.Empty);
    }

    public string BottomCrossTieEndHookTypeName
    {
        get => _bottomCrossTieEndHookTypeName;
        set => SetAndRecalc(ref _bottomCrossTieEndHookTypeName, value ?? string.Empty);
    }

    public bool BottomOverrideCrossTieHookLengths
    {
        get => _bottomOverrideCrossTieHookLengths;
        set => SetAndRecalc(ref _bottomOverrideCrossTieHookLengths, value);
    }

    public double BottomCrossTieStartHookLength_mm
    {
        get => _bottomCrossTieStartHookLength_mm;
        set => SetAndRecalc(ref _bottomCrossTieStartHookLength_mm, value);
    }

    public double BottomCrossTieEndHookLength_mm
    {
        get => _bottomCrossTieEndHookLength_mm;
        set => SetAndRecalc(ref _bottomCrossTieEndHookLength_mm, value);
    }

    // Upper Zone (@200)
    public bool UpperZoneEnabled
    {
        get => _upperZoneEnabled;
        set => SetAndRecalc(ref _upperZoneEnabled, value);
    }

    public double UpperZoneSpacing_mm
    {
        get => _upperZoneSpacing_mm;
        set => SetAndRecalc(ref _upperZoneSpacing_mm, value);
    }

    public bool UpperHoopEnabled
    {
        get => _upperHoopEnabled;
        set => SetAndRecalc(ref _upperHoopEnabled, value);
    }

    public string UpperHoopBarTypeName
    {
        get => _upperHoopBarTypeName;
        set => SetAndRecalc(ref _upperHoopBarTypeName, value ?? string.Empty);
    }

    public string UpperHoopShapeName
    {
        get => _upperHoopShapeName;
        set => SetAndRecalc(ref _upperHoopShapeName, value ?? string.Empty);
    }

    public double UpperHoopLegOuterLength_mm
    {
        get => _upperHoopLegOuterLength_mm;
        set => SetAndRecalc(ref _upperHoopLegOuterLength_mm, value);
    }

    public string UpperHoopHookTypeName
    {
        get => _upperHoopHookTypeName;
        set => SetAndRecalc(ref _upperHoopHookTypeName, value ?? string.Empty);
    }

    public bool UpperCrossTieYEnabled
    {
        get => _upperCrossTieYEnabled;
        set => SetAndRecalc(ref _upperCrossTieYEnabled, value);
    }

    public string UpperCrossTieYBarTypeName
    {
        get => _upperCrossTieYBarTypeName;
        set => SetAndRecalc(ref _upperCrossTieYBarTypeName, value ?? string.Empty);
    }

    public string UpperCrossTieYShapeName
    {
        get => _upperCrossTieYShapeName;
        set => SetAndRecalc(ref _upperCrossTieYShapeName, value ?? string.Empty);
    }

    public int UpperCrossTieYCount
    {
        get => _upperCrossTieYCount;
        set => SetAndRecalc(ref _upperCrossTieYCount, value);
    }

    public bool UpperCrossTieXEnabled
    {
        get => _upperCrossTieXEnabled;
        set => SetAndRecalc(ref _upperCrossTieXEnabled, value);
    }

    public string UpperCrossTieXBarTypeName
    {
        get => _upperCrossTieXBarTypeName;
        set => SetAndRecalc(ref _upperCrossTieXBarTypeName, value ?? string.Empty);
    }

    public string UpperCrossTieXShapeName
    {
        get => _upperCrossTieXShapeName;
        set => SetAndRecalc(ref _upperCrossTieXShapeName, value ?? string.Empty);
    }

    public int UpperCrossTieXCount
    {
        get => _upperCrossTieXCount;
        set => SetAndRecalc(ref _upperCrossTieXCount, value);
    }

    public string UpperCrossTieStartHookTypeName
    {
        get => _upperCrossTieStartHookTypeName;
        set => SetAndRecalc(ref _upperCrossTieStartHookTypeName, value ?? string.Empty);
    }

    public string UpperCrossTieEndHookTypeName
    {
        get => _upperCrossTieEndHookTypeName;
        set => SetAndRecalc(ref _upperCrossTieEndHookTypeName, value ?? string.Empty);
    }

    public bool UpperOverrideCrossTieHookLengths
    {
        get => _upperOverrideCrossTieHookLengths;
        set => SetAndRecalc(ref _upperOverrideCrossTieHookLengths, value);
    }

    public double UpperCrossTieStartHookLength_mm
    {
        get => _upperCrossTieStartHookLength_mm;
        set => SetAndRecalc(ref _upperCrossTieStartHookLength_mm, value);
    }

    public double UpperCrossTieEndHookLength_mm
    {
        get => _upperCrossTieEndHookLength_mm;
        set => SetAndRecalc(ref _upperCrossTieEndHookLength_mm, value);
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
    public ColumnPlan? CurrentPlan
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

    public ColumnRebarConfig BuildFinalConfig()
    {
        return new ColumnRebarConfig
        {
            PresetName = string.IsNullOrWhiteSpace(PresetName) ? "HBR2-Column-P147S" : PresetName.Trim(),
            UseHostCovers = UseHostCovers,
            CoverSide_mm = CoverSide_mm,
            CoverTop_mm = CoverTop_mm,
            CoverBot_mm = CoverBot_mm,
            AutoTransferMissingStandards = AutoTransferMissingStandards,
            StandardTemplateRvtPath = StandardTemplateRvtPath,
            Longitudinal = new ColumnLongitudinalConfig
            {
                Enabled = LongitudinalEnabled,
                BarDiameter_mm = LongitudinalBarDiameter_mm,
                StarterShapeName = StarterShapeName,
                StraightShapeName = StraightShapeName,
                LongFaceBarTypeName = LongFaceBarTypeName,
                LongFaceSpacing_mm = LongFaceSpacing_mm,
                ShortFacePosYBarTypes = new ShortFaceBarTypesConfig
                {
                    Tier1 = ShortFacePosYTier1,
                    Tier2 = ShortFacePosYTier2,
                    Tier3 = ShortFacePosYTier3
                },
                ShortFaceNegYBarTypes = new ShortFaceBarTypesConfig
                {
                    Tier1 = ShortFaceNegYTier1,
                    Tier2 = ShortFaceNegYTier2,
                    Tier3 = ShortFaceNegYTier3
                },
                ShortFaceSpacing_mm = ShortFaceSpacing_mm,
                BottomEmbedmentLong_mm = BottomEmbedmentLong_mm,
                BottomEmbedmentShort_mm = BottomEmbedmentShort_mm,
                BottomFootOuterLength_mm = BottomFootOuterLength_mm,
                StarterTopZ_mm = StarterTopZ_mm,
                MidTierLength_mm = MidTierLength_mm,
                LapLength_mm = LapLength_mm,
                TopProtrusionAboveColumn_mm = TopProtrusionAboveColumn_mm,
                MaxStockLength_mm = MaxStockLength_mm,
                UseDetectedPilecapForEmbedment = UseDetectedPilecapForEmbedment,
                PilecapBottomClearance_mm = PilecapBottomClearance_mm,
                UseDetectedPierheadForTop = UseDetectedPierheadForTop,
                PierheadTopClearance_mm = PierheadTopClearance_mm,
                ContactSpliceShift_mm = ContactSpliceShift_mm
            },
            Transverse = new ColumnTransverseConfig
            {
                BarDiameter_mm = TransverseBarDiameter_mm,
                BottomZoneStartZ_mm = BottomZoneStartZ_mm,
                BottomZoneTopZ_mm = BottomZoneTopZ_mm,
                UpperZoneStartZ_mm = UpperZoneStartZ_mm,
                UpperZoneTopZOffsetFromMainTop_mm = UpperZoneTopZOffsetFromMainTop_mm,
                BottomZone = new TransverseZoneConfig
                {
                    Enabled = BottomZoneEnabled,
                    Spacing_mm = BottomZoneSpacing_mm,
                    HoopEnabled = BottomHoopEnabled,
                    HoopBarTypeName = BottomHoopBarTypeName,
                    HoopShapeName = BottomHoopShapeName,
                    HoopLegOuterLength_mm = BottomHoopLegOuterLength_mm,
                    HoopHookTypeName = BottomHoopHookTypeName,
                    CrossTieYEnabled = BottomCrossTieYEnabled,
                    CrossTieYBarTypeName = BottomCrossTieYBarTypeName,
                    CrossTieYShapeName = BottomCrossTieYShapeName,
                    CrossTieYCount = BottomCrossTieYCount,
                    CrossTieXEnabled = BottomCrossTieXEnabled,
                    CrossTieXBarTypeName = BottomCrossTieXBarTypeName,
                    CrossTieXShapeName = BottomCrossTieXShapeName,
                    CrossTieXCount = BottomCrossTieXCount,
                    CrossTieStartHookTypeName = BottomCrossTieStartHookTypeName,
                    CrossTieEndHookTypeName = BottomCrossTieEndHookTypeName,
                    OverrideCrossTieHookLengths = BottomOverrideCrossTieHookLengths,
                    CrossTieStartHookLength_mm = BottomCrossTieStartHookLength_mm,
                    CrossTieEndHookLength_mm = BottomCrossTieEndHookLength_mm
                },
                UpperZone = new TransverseZoneConfig
                {
                    Enabled = UpperZoneEnabled,
                    Spacing_mm = UpperZoneSpacing_mm,
                    HoopEnabled = UpperHoopEnabled,
                    HoopBarTypeName = UpperHoopBarTypeName,
                    HoopShapeName = UpperHoopShapeName,
                    HoopLegOuterLength_mm = UpperHoopLegOuterLength_mm,
                    HoopHookTypeName = UpperHoopHookTypeName,
                    CrossTieYEnabled = UpperCrossTieYEnabled,
                    CrossTieYBarTypeName = UpperCrossTieYBarTypeName,
                    CrossTieYShapeName = UpperCrossTieYShapeName,
                    CrossTieYCount = UpperCrossTieYCount,
                    CrossTieXEnabled = UpperCrossTieXEnabled,
                    CrossTieXBarTypeName = UpperCrossTieXBarTypeName,
                    CrossTieXShapeName = UpperCrossTieXShapeName,
                    CrossTieXCount = UpperCrossTieXCount,
                    CrossTieStartHookTypeName = UpperCrossTieStartHookTypeName,
                    CrossTieEndHookTypeName = UpperCrossTieEndHookTypeName,
                    OverrideCrossTieHookLengths = UpperOverrideCrossTieHookLengths,
                    CrossTieStartHookLength_mm = UpperCrossTieStartHookLength_mm,
                    CrossTieEndHookLength_mm = UpperCrossTieEndHookLength_mm
                }
            },
            Naming = new ColumnNamingConfig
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

    public void ApplyConfig(ColumnRebarConfig source)
    {
        ColumnRebarConfig cfg = (source ?? ColumnRebarConfig.CreateHbr2P147SDefault()).Clone();
        _isLoading = true;
        try
        {
            PresetName = cfg.PresetName;
            if (PresetNames.Contains(cfg.PresetName))
                SelectedPresetName = cfg.PresetName;

            UseHostCovers = cfg.UseHostCovers;
            CoverSide_mm = cfg.CoverSide_mm;
            CoverTop_mm = cfg.CoverTop_mm;
            CoverBot_mm = cfg.CoverBot_mm;
            AutoTransferMissingStandards = cfg.AutoTransferMissingStandards;
            StandardTemplateRvtPath = cfg.StandardTemplateRvtPath;

            // Longitudinal
            LongitudinalEnabled = cfg.Longitudinal.Enabled;
            LongitudinalBarDiameter_mm = cfg.Longitudinal.BarDiameter_mm;
            StarterShapeName = cfg.Longitudinal.StarterShapeName;
            StraightShapeName = cfg.Longitudinal.StraightShapeName;
            LongFaceBarTypeName = cfg.Longitudinal.LongFaceBarTypeName;
            LongFaceSpacing_mm = cfg.Longitudinal.LongFaceSpacing_mm;
            ShortFacePosYTier1 = cfg.Longitudinal.ShortFacePosYBarTypes.Tier1;
            ShortFacePosYTier2 = cfg.Longitudinal.ShortFacePosYBarTypes.Tier2;
            ShortFacePosYTier3 = cfg.Longitudinal.ShortFacePosYBarTypes.Tier3;
            ShortFaceNegYTier1 = cfg.Longitudinal.ShortFaceNegYBarTypes.Tier1;
            ShortFaceNegYTier2 = cfg.Longitudinal.ShortFaceNegYBarTypes.Tier2;
            ShortFaceNegYTier3 = cfg.Longitudinal.ShortFaceNegYBarTypes.Tier3;
            ShortFaceSpacing_mm = cfg.Longitudinal.ShortFaceSpacing_mm;
            BottomEmbedmentLong_mm = cfg.Longitudinal.BottomEmbedmentLong_mm;
            BottomEmbedmentShort_mm = cfg.Longitudinal.BottomEmbedmentShort_mm;
            BottomFootOuterLength_mm = cfg.Longitudinal.BottomFootOuterLength_mm;
            StarterTopZ_mm = cfg.Longitudinal.StarterTopZ_mm;
            MidTierLength_mm = cfg.Longitudinal.MidTierLength_mm;
            LapLength_mm = cfg.Longitudinal.LapLength_mm;
            TopProtrusionAboveColumn_mm = cfg.Longitudinal.TopProtrusionAboveColumn_mm;
            MaxStockLength_mm = cfg.Longitudinal.MaxStockLength_mm;
            UseDetectedPilecapForEmbedment = cfg.Longitudinal.UseDetectedPilecapForEmbedment;
            PilecapBottomClearance_mm = cfg.Longitudinal.PilecapBottomClearance_mm;
            UseDetectedPierheadForTop = cfg.Longitudinal.UseDetectedPierheadForTop;
            PierheadTopClearance_mm = cfg.Longitudinal.PierheadTopClearance_mm;
            ContactSpliceShift_mm = cfg.Longitudinal.ContactSpliceShift_mm;

            // Transverse shared
            TransverseBarDiameter_mm = cfg.Transverse.BarDiameter_mm;
            BottomZoneStartZ_mm = cfg.Transverse.BottomZoneStartZ_mm;
            BottomZoneTopZ_mm = cfg.Transverse.BottomZoneTopZ_mm;
            UpperZoneStartZ_mm = cfg.Transverse.UpperZoneStartZ_mm;
            UpperZoneTopZOffsetFromMainTop_mm = cfg.Transverse.UpperZoneTopZOffsetFromMainTop_mm;

            // Bottom zone
            BottomZoneEnabled = cfg.Transverse.BottomZone.Enabled;
            BottomZoneSpacing_mm = cfg.Transverse.BottomZone.Spacing_mm;
            BottomHoopEnabled = cfg.Transverse.BottomZone.HoopEnabled;
            BottomHoopBarTypeName = cfg.Transverse.BottomZone.HoopBarTypeName;
            BottomHoopShapeName = cfg.Transverse.BottomZone.HoopShapeName;
            BottomHoopLegOuterLength_mm = cfg.Transverse.BottomZone.HoopLegOuterLength_mm;
            BottomHoopHookTypeName = cfg.Transverse.BottomZone.HoopHookTypeName;
            BottomCrossTieYEnabled = cfg.Transverse.BottomZone.CrossTieYEnabled;
            BottomCrossTieYBarTypeName = cfg.Transverse.BottomZone.CrossTieYBarTypeName;
            BottomCrossTieYShapeName = cfg.Transverse.BottomZone.CrossTieYShapeName;
            BottomCrossTieYCount = cfg.Transverse.BottomZone.CrossTieYCount;
            BottomCrossTieXEnabled = cfg.Transverse.BottomZone.CrossTieXEnabled;
            BottomCrossTieXBarTypeName = cfg.Transverse.BottomZone.CrossTieXBarTypeName;
            BottomCrossTieXShapeName = cfg.Transverse.BottomZone.CrossTieXShapeName;
            BottomCrossTieXCount = cfg.Transverse.BottomZone.CrossTieXCount;
            BottomCrossTieStartHookTypeName = cfg.Transverse.BottomZone.CrossTieStartHookTypeName;
            BottomCrossTieEndHookTypeName = cfg.Transverse.BottomZone.CrossTieEndHookTypeName;
            BottomOverrideCrossTieHookLengths = cfg.Transverse.BottomZone.OverrideCrossTieHookLengths;
            BottomCrossTieStartHookLength_mm = cfg.Transverse.BottomZone.CrossTieStartHookLength_mm;
            BottomCrossTieEndHookLength_mm = cfg.Transverse.BottomZone.CrossTieEndHookLength_mm;

            // Upper zone
            UpperZoneEnabled = cfg.Transverse.UpperZone.Enabled;
            UpperZoneSpacing_mm = cfg.Transverse.UpperZone.Spacing_mm;
            UpperHoopEnabled = cfg.Transverse.UpperZone.HoopEnabled;
            UpperHoopBarTypeName = cfg.Transverse.UpperZone.HoopBarTypeName;
            UpperHoopShapeName = cfg.Transverse.UpperZone.HoopShapeName;
            UpperHoopLegOuterLength_mm = cfg.Transverse.UpperZone.HoopLegOuterLength_mm;
            UpperHoopHookTypeName = cfg.Transverse.UpperZone.HoopHookTypeName;
            UpperCrossTieYEnabled = cfg.Transverse.UpperZone.CrossTieYEnabled;
            UpperCrossTieYBarTypeName = cfg.Transverse.UpperZone.CrossTieYBarTypeName;
            UpperCrossTieYShapeName = cfg.Transverse.UpperZone.CrossTieYShapeName;
            UpperCrossTieYCount = cfg.Transverse.UpperZone.CrossTieYCount;
            UpperCrossTieXEnabled = cfg.Transverse.UpperZone.CrossTieXEnabled;
            UpperCrossTieXBarTypeName = cfg.Transverse.UpperZone.CrossTieXBarTypeName;
            UpperCrossTieXShapeName = cfg.Transverse.UpperZone.CrossTieXShapeName;
            UpperCrossTieXCount = cfg.Transverse.UpperZone.CrossTieXCount;
            UpperCrossTieStartHookTypeName = cfg.Transverse.UpperZone.CrossTieStartHookTypeName;
            UpperCrossTieEndHookTypeName = cfg.Transverse.UpperZone.CrossTieEndHookTypeName;
            UpperOverrideCrossTieHookLengths = cfg.Transverse.UpperZone.OverrideCrossTieHookLengths;
            UpperCrossTieStartHookLength_mm = cfg.Transverse.UpperZone.CrossTieStartHookLength_mm;
            UpperCrossTieEndHookLength_mm = cfg.Transverse.UpperZone.CrossTieEndHookLength_mm;

            // Naming
            CommentTagPrefix = cfg.Naming.CommentTagPrefix;
            ReplaceExistingBuilderBars = cfg.Naming.ReplaceExistingBuilderBars;
            ScheduleMark = cfg.Naming.ScheduleMark;
            SetPartitionFromHostName = cfg.Naming.SetPartitionFromHostName;
            SetUnobscuredInActive3D = cfg.Naming.SetUnobscuredInActive3D;
            Create3DColorFilters = cfg.Naming.Create3DColorFilters;

            MarkConfigItemViewModel.LoadInto(MarkConfigItems, cfg.MarkConfigs, ColumnRebarConfig.CreateDefaultMarkConfigs(), RecalculatePlan);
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
            ColumnRebarConfig loaded = _presetService.LoadPreset(SelectedPresetName);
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
            ColumnRebarConfig config = BuildFinalConfig();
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
        ApplyConfig(ColumnRebarConfig.CreateHbr2P147SDefault());
    }

    private void ExportPreset()
    {
        try
        {
            var dlg = new SaveFileDialog
            {
                Title = "Ekspor Konfigurasi Kolom (JSON)",
                Filter = "JSON Files (*.json)|*.json|All Files (*.*)|*.*",
                FileName = $"{(string.IsNullOrWhiteSpace(PresetName) ? "ColumnConfig" : PresetName.Trim())}.json"
            };
            if (dlg.ShowDialog() == true)
            {
                ColumnRebarConfig cfg = BuildFinalConfig();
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
                Title = "Impor Konfigurasi Kolom (JSON)",
                Filter = "JSON Files (*.json)|*.json|All Files (*.*)|*.*"
            };
            if (dlg.ShowDialog() == true)
            {
                ColumnRebarConfig loaded = _presetService.ImportFromFile(dlg.FileName);
                ApplyConfig(loaded);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Gagal mengimpor preset: {ex.Message}", "Import Error", MessageBoxButton.OK, MessageBoxImage.Warning);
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

    private void NotifyHostSummaryChanged()
    {
        OnPropertyChanged(nameof(HostCountText));
        OnPropertyChanged(nameof(HostSummaryBadgeText));
        OnPropertyChanged(nameof(HostDimensionsText));
        OnPropertyChanged(nameof(HostCornerRadiusText));
        OnPropertyChanged(nameof(HostCoverSummaryText));
        OnPropertyChanged(nameof(DetectedPilecapText));
        OnPropertyChanged(nameof(DetectedPierheadText));
    }

    private void RecalculatePlan()
    {
        if (_isLoading) return;

        try
        {
            ColumnRebarConfig config = BuildFinalConfig();
            ColumnPlan plan = ColumnLayoutCalculator.Calculate(SelectedPreviewHost, config);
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

    private void RebuildBreakdown(ColumnPlan plan)
    {
        BreakdownRows.Clear();
        TypeBreakdownRows.Clear();

        var orderedGroups = new List<(string Key, string Label, string BarType)>();
        var setCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var barCounts = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (ColumnBarSetPlan set in plan.BarSets)
        {
            (string groupKey, string label) = ClassifyGroup(set.GroupName, set.Role);
            string compositeKey = $"{groupKey}|{set.BarTypeName}";

            if (!setCounts.ContainsKey(compositeKey))
            {
                orderedGroups.Add((compositeKey, label, set.BarTypeName));
                setCounts[compositeKey] = 0;
                barCounts[compositeKey] = 0;
            }

            setCounts[compositeKey]++;
            barCounts[compositeKey] += set.BarCount;
        }

        foreach ((string key, string label, string barType) in orderedGroups)
        {
            int bars = barCounts[key];
            BreakdownRows.Add(new ColumnBreakdownRow
            {
                Role = label,
                BarType = barType,
                Sets = setCounts[key],
                Bars = bars,
                BarsDisplay = bars.ToString("N0", IdCulture)
            });
        }

        foreach (KeyValuePair<string, int> kv in plan.BarCountByType.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
        {
            int sets = plan.SetCountByType.TryGetValue(kv.Key, out int sc) ? sc : 0;
            TypeBreakdownRows.Add(new ColumnBreakdownRow
            {
                Role = kv.Key,
                BarType = kv.Key,
                Sets = sets,
                Bars = kv.Value,
                BarsDisplay = kv.Value.ToString("N0", IdCulture)
            });
        }
    }

    private static (string Key, string Label) ClassifyGroup(string groupName, string role)
    {
        if (groupName.Equals("MainLong", StringComparison.OrdinalIgnoreCase))
            return ("MainLong", "Utama Sisi Panjang (±X)");
        if (groupName.Equals("MainShort", StringComparison.OrdinalIgnoreCase))
        {
            if (role.Contains("PosY", StringComparison.OrdinalIgnoreCase))
                return ("MainShortPosY", "Utama Sisi Pendek (+Y)");
            if (role.Contains("NegY", StringComparison.OrdinalIgnoreCase))
                return ("MainShortNegY", "Utama Sisi Pendek (-Y)");
            return ("MainShort", "Utama Sisi Pendek (±Y)");
        }
        if (groupName.Equals("BottomHoop", StringComparison.OrdinalIgnoreCase))
            return ("BottomHoop", "U-Hoop Zona Bawah");
        if (groupName.Equals("BottomCrossTieY", StringComparison.OrdinalIgnoreCase))
            return ("BottomCrossTieY", "Cross-Tie Y Bawah");
        if (groupName.Equals("BottomCrossTieX", StringComparison.OrdinalIgnoreCase))
            return ("BottomCrossTieX", "Cross-Tie X Bawah");
        if (groupName.Equals("UpperHoop", StringComparison.OrdinalIgnoreCase))
            return ("UpperHoop", "U-Hoop Zona Atas");
        if (groupName.Equals("UpperCrossTieY", StringComparison.OrdinalIgnoreCase))
            return ("UpperCrossTieY", "Cross-Tie Y Atas");
        if (groupName.Equals("UpperCrossTieX", StringComparison.OrdinalIgnoreCase))
            return ("UpperCrossTieX", "Cross-Tie X Atas");

        return (groupName, groupName);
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
