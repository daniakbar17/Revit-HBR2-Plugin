using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using BoredpileRebarBuilder.PedestalLrb.Core;
using BoredpileRebarBuilder.PedestalLrb.Models;
using BoredpileRebarBuilder.PedestalLrb.Services;
using BoredpileRebarBuilder.UI;
using Microsoft.Win32;

namespace BoredpileRebarBuilder.PedestalLrb.UI;

internal sealed class PedestalLrbRelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    public PedestalLrbRelayCommand(Action execute, Func<bool>? canExecute = null)
        : this(_ => execute(), canExecute is null ? null : _ => canExecute())
    {
    }

    public PedestalLrbRelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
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
}

public sealed class PedestalLrbBreakdownRow
{
    public string Role { get; init; } = string.Empty;
    public string BarType { get; init; } = string.Empty;
    public int Sets { get; init; }
    public int Bars { get; init; }
    public string MassDisplay { get; init; } = string.Empty;
}

public sealed class PedestalLrbBuilderViewModel : INotifyPropertyChanged
{
    private readonly IReadOnlyList<PedestalLrbGeometryInfo> _pedestals;
    private readonly PedestalLrbPresetService _presetService;
    private PedestalLrbRebarConfig _config;
    private PedestalLrbPlan _currentPlan = new();
    private PedestalLrbGeometryInfo _activeGeometry;
    private string _selectedPresetName = string.Empty;
    private string _statusMessage = "Siap membangun tulangan Pedestal LRB.";

    public PedestalLrbBuilderViewModel(
        IReadOnlyList<PedestalLrbGeometryInfo> pedestals,
        PedestalLrbRebarConfig initialConfig,
        PedestalLrbPresetService? presetService = null)
    {
        if (pedestals is null || pedestals.Count == 0)
            throw new ArgumentException("Minimal satu Pedestal LRB harus dipilih.", nameof(pedestals));

        _pedestals = pedestals;
        _activeGeometry = pedestals[0];
        _config = (initialConfig ?? PedestalLrbRebarConfig.CreateHbr2P147SDefault()).Clone();
        _presetService = presetService ?? new PedestalLrbPresetService();

        PresetNames = new ObservableCollection<string>(_presetService.ListPresetNames());
        _selectedPresetName = PresetNames.Contains(_config.PresetName)
            ? _config.PresetName
            : (PresetNames.FirstOrDefault() ?? _config.PresetName);

        LoadPresetCommand = new PedestalLrbRelayCommand(LoadSelectedPreset);
        SavePresetCommand = new PedestalLrbRelayCommand(SaveCurrentPreset);
        ImportPresetCommand = new PedestalLrbRelayCommand(ImportPreset);
        ExportPresetCommand = new PedestalLrbRelayCommand(ExportPreset);
        ResetDefaultCommand = new PedestalLrbRelayCommand(ResetDefault);
        BuildCommand = new PedestalLrbRelayCommand(OnBuild);
        BrowseTemplateRvtCommand = new PedestalLrbRelayCommand(ExecuteBrowseTemplateRvt);
        EnableAllMarksCommand = new PedestalLrbRelayCommand(() => { foreach (var m in MarkConfigItems) m.Enabled = true; });
        ResetMarkConfigsCommand = new PedestalLrbRelayCommand(() =>
        {
            _config.MarkConfigs = PedestalLrbRebarConfig.CreateDefaultMarkConfigs();
            LoadMarkConfigItems();
            Recalculate();
        });

        LoadMarkConfigItems();
        Recalculate();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? BuildRequested;

    public ObservableCollection<string> PresetNames { get; }
    public ObservableCollection<PedestalLrbBreakdownRow> BreakdownRows { get; } = new();
    public ObservableCollection<MarkConfigItemViewModel> MarkConfigItems { get; } = new();
    public IReadOnlyList<PedestalLrbHookOrientation> HookOrientationOptions { get; } =
        new[] { PedestalLrbHookOrientation.Left, PedestalLrbHookOrientation.Right };

    public IReadOnlyList<PedestalLrbGeometryInfo> Pedestals => _pedestals;
    public PedestalLrbRebarConfig Config => _config;
    public PedestalLrbPlan CurrentPlan => _currentPlan;

    public ICommand LoadPresetCommand { get; }
    public ICommand SavePresetCommand { get; }
    public ICommand EnableAllMarksCommand { get; }
    public ICommand ResetMarkConfigsCommand { get; }
    public ICommand ImportPresetCommand { get; }
    public ICommand ExportPresetCommand { get; }
    public ICommand ResetDefaultCommand { get; }
    public ICommand BuildCommand { get; }
    public ICommand BrowseTemplateRvtCommand { get; }

    public string HostSummaryText => _pedestals.Count == 1
        ? $"{_activeGeometry.HostName} (ID {_activeGeometry.HostId}) — {_activeGeometry.LengthX_mm:F0} × {_activeGeometry.WidthY_mm:F0} × {_activeGeometry.HeightZ_mm:F0} mm"
        : $"{_pedestals.Count} Pedestal LRB dipilih (contoh: {_activeGeometry.HostName} {_activeGeometry.LengthX_mm:F0}×{_activeGeometry.WidthY_mm:F0}×{_activeGeometry.HeightZ_mm:F0} mm)";

    public string SelectedPresetName
    {
        get => _selectedPresetName;
        set { _selectedPresetName = value; OnPropertyChanged(); }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set { _statusMessage = value; OnPropertyChanged(); }
    }

    public string SummaryText =>
        $"Total: {_currentPlan.TotalSets} set | {_currentPlan.TotalBars} batang | Estimasi berat: {_currentPlan.EstimatedTotalMass_kg:F1} kg";

    public string WarningsText => _currentPlan.Warnings.Count == 0
        ? "Tidak ada peringatan."
        : string.Join(" • ", _currentPlan.Warnings);

    // Cover & Naming
    public bool UseHostCoverParameters
    {
        get => _config.UseHostCoverParameters;
        set { _config.UseHostCoverParameters = value; Recalculate(); OnPropertyChanged(); }
    }

    public double CoverSide_mm
    {
        get => _config.CoverSide_mm;
        set { _config.CoverSide_mm = value; Recalculate(); OnPropertyChanged(); }
    }

    public string ScheduleMark
    {
        get => _config.Naming.ScheduleMark;
        set { _config.Naming.ScheduleMark = value; OnPropertyChanged(); }
    }

    public bool ReplaceExistingBuilderBars
    {
        get => _config.Naming.ReplaceExistingBuilderBars;
        set { _config.Naming.ReplaceExistingBuilderBars = value; OnPropertyChanged(); }
    }

    public bool SetUnobscuredInActive3D
    {
        get => _config.Naming.SetUnobscuredInActive3D;
        set { _config.Naming.SetUnobscuredInActive3D = value; OnPropertyChanged(); }
    }

    public bool Create3DColorFilters
    {
        get => _config.Naming.Create3DColorFilters;
        set { _config.Naming.Create3DColorFilters = value; OnPropertyChanged(); }
    }

    public bool AutoTransferMissingStandards
    {
        get => _config.AutoTransferMissingStandards;
        set { _config.AutoTransferMissingStandards = value; OnPropertyChanged(); }
    }

    public string StandardTemplateRvtPath
    {
        get => _config.StandardTemplateRvtPath;
        set { _config.StandardTemplateRvtPath = value ?? string.Empty; OnPropertyChanged(); }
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

    // B1 LRB
    public bool B1Enabled { get => _config.B1.Enabled; set { _config.B1.Enabled = value; Recalculate(); OnPropertyChanged(); } }
    public string B1BarTypeName { get => _config.B1.BarTypeName; set { _config.B1.BarTypeName = value; Recalculate(); OnPropertyChanged(); } }
    public int B1Quantity { get => _config.B1.Quantity; set { _config.B1.Quantity = Math.Max(1, value); Recalculate(); OnPropertyChanged(); } }
    public double B1TopClearance_mm { get => _config.B1.TopClearance_mm; set { _config.B1.TopClearance_mm = value; Recalculate(); OnPropertyChanged(); } }
    public double B1BottomEmbedment_mm { get => _config.B1.BottomEmbedment_mm; set { _config.B1.BottomEmbedment_mm = value; Recalculate(); OnPropertyChanged(); } }
    public bool B1IncludeHooks { get => _config.B1.IncludeHooks; set { _config.B1.IncludeHooks = value; Recalculate(); OnPropertyChanged(); } }
    public PedestalLrbHookOrientation B1StartHookOrientation { get => _config.B1.StartHookOrientation; set { _config.B1.StartHookOrientation = value; Recalculate(); OnPropertyChanged(); } }
    public PedestalLrbHookOrientation B1EndHookOrientation { get => _config.B1.EndHookOrientation; set { _config.B1.EndHookOrientation = value; Recalculate(); OnPropertyChanged(); } }
    public double B1StartHookRotation_deg { get => _config.B1.StartHookRotation_deg; set { _config.B1.StartHookRotation_deg = value; Recalculate(); OnPropertyChanged(); } }
    public double B1EndHookRotation_deg { get => _config.B1.EndHookRotation_deg; set { _config.B1.EndHookRotation_deg = value; Recalculate(); OnPropertyChanged(); } }

    // B2
    public bool B2Enabled { get => _config.B2.Enabled; set { _config.B2.Enabled = value; Recalculate(); OnPropertyChanged(); } }
    public string B2BarTypeName { get => _config.B2.BarTypeName; set { _config.B2.BarTypeName = value; Recalculate(); OnPropertyChanged(); } }
    public int B2Quantity { get => _config.B2.Quantity; set { _config.B2.Quantity = Math.Max(1, value); Recalculate(); OnPropertyChanged(); } }
    public double B2TopClearance_mm { get => _config.B2.TopClearance_mm; set { _config.B2.TopClearance_mm = value; Recalculate(); OnPropertyChanged(); } }
    public double B2BottomEmbedment_mm { get => _config.B2.BottomEmbedment_mm; set { _config.B2.BottomEmbedment_mm = value; Recalculate(); OnPropertyChanged(); } }
    public bool B2IncludeHooks { get => _config.B2.IncludeHooks; set { _config.B2.IncludeHooks = value; Recalculate(); OnPropertyChanged(); } }
    public PedestalLrbHookOrientation B2StartHookOrientation { get => _config.B2.StartHookOrientation; set { _config.B2.StartHookOrientation = value; Recalculate(); OnPropertyChanged(); } }
    public PedestalLrbHookOrientation B2EndHookOrientation { get => _config.B2.EndHookOrientation; set { _config.B2.EndHookOrientation = value; Recalculate(); OnPropertyChanged(); } }
    public double B2StartHookRotation_deg { get => _config.B2.StartHookRotation_deg; set { _config.B2.StartHookRotation_deg = value; Recalculate(); OnPropertyChanged(); } }
    public double B2EndHookRotation_deg { get => _config.B2.EndHookRotation_deg; set { _config.B2.EndHookRotation_deg = value; Recalculate(); OnPropertyChanged(); } }

    // B3
    public bool B3Enabled { get => _config.B3.Enabled; set { _config.B3.Enabled = value; Recalculate(); OnPropertyChanged(); } }
    public string B3BarTypeName { get => _config.B3.BarTypeName; set { _config.B3.BarTypeName = value; Recalculate(); OnPropertyChanged(); } }
    public int B3Quantity { get => _config.B3.Quantity; set { _config.B3.Quantity = Math.Max(1, value); Recalculate(); OnPropertyChanged(); } }
    public double B3Spacing_mm { get => _config.B3.Spacing_mm; set { _config.B3.Spacing_mm = value; Recalculate(); OnPropertyChanged(); } }
    public double B3BottomOffset_mm { get => _config.B3.BottomOffset_mm; set { _config.B3.BottomOffset_mm = value; Recalculate(); OnPropertyChanged(); } }
    public double B3HookRotation_deg { get => _config.B3.StartHookRotation_deg; set { _config.B3.StartHookRotation_deg = value; _config.B3.EndHookRotation_deg = value; Recalculate(); OnPropertyChanged(); } }

    // B4
    public bool B4Enabled { get => _config.B4.Enabled; set { _config.B4.Enabled = value; Recalculate(); OnPropertyChanged(); } }
    public string B4BarTypeName { get => _config.B4.BarTypeName; set { _config.B4.BarTypeName = value; Recalculate(); OnPropertyChanged(); } }
    public int B4Quantity { get => _config.B4.Quantity; set { _config.B4.Quantity = Math.Max(1, value); Recalculate(); OnPropertyChanged(); } }
    public double B4Spacing_mm { get => _config.B4.Spacing_mm; set { _config.B4.Spacing_mm = value; Recalculate(); OnPropertyChanged(); } }
    public double B4BottomOffset_mm { get => _config.B4.BottomOffset_mm; set { _config.B4.BottomOffset_mm = value; Recalculate(); OnPropertyChanged(); } }
    public double B4HookRotation_deg { get => _config.B4.StartHookRotation_deg; set { _config.B4.StartHookRotation_deg = value; _config.B4.EndHookRotation_deg = value; Recalculate(); OnPropertyChanged(); } }

    // B5
    public bool B5Enabled { get => _config.B5.Enabled; set { _config.B5.Enabled = value; Recalculate(); OnPropertyChanged(); } }
    public string B5BarTypeName { get => _config.B5.BarTypeName; set { _config.B5.BarTypeName = value; Recalculate(); OnPropertyChanged(); } }
    public int B5Quantity { get => _config.B5.Quantity; set { _config.B5.Quantity = Math.Max(1, value); Recalculate(); OnPropertyChanged(); } }
    public double B5Spacing_mm { get => _config.B5.Spacing_mm; set { _config.B5.Spacing_mm = value; Recalculate(); OnPropertyChanged(); } }
    public double B5BottomOffset_mm { get => _config.B5.BottomOffset_mm; set { _config.B5.BottomOffset_mm = value; Recalculate(); OnPropertyChanged(); } }
    public double B5HookRotation_deg { get => _config.B5.StartHookRotation_deg; set { _config.B5.StartHookRotation_deg = value; _config.B5.EndHookRotation_deg = value; Recalculate(); OnPropertyChanged(); } }

    private void Recalculate()
    {
        try
        {
            _currentPlan = PedestalLrbLayoutCalculator.Calculate(_activeGeometry, _config);
            BreakdownRows.Clear();
            foreach (PedestalLrbBarSetPlan set in _currentPlan.BarSets)
            {
                BreakdownRows.Add(new PedestalLrbBreakdownRow
                {
                    Role = set.Role,
                    BarType = set.BarTypeName,
                    Sets = 1,
                    Bars = set.Quantity,
                    MassDisplay = $"{set.EstimatedMass_kg:F1} kg"
                });
            }

            OnPropertyChanged(nameof(CurrentPlan));
            OnPropertyChanged(nameof(SummaryText));
            OnPropertyChanged(nameof(WarningsText));
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error kalkulasi: {ex.Message}";
        }
    }

    private void LoadSelectedPreset()
    {
        if (string.IsNullOrWhiteSpace(SelectedPresetName))
            return;

        try
        {
            _config = _presetService.LoadPreset(SelectedPresetName);
            RefreshAllProperties();
            StatusMessage = $"Preset '{SelectedPresetName}' dimuat.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Gagal memuat preset: {ex.Message}";
        }
    }

    private void SaveCurrentPreset()
    {
        try
        {
            _config.PresetName = string.IsNullOrWhiteSpace(SelectedPresetName) ? "HBR2-PedestalLRB-P147S" : SelectedPresetName;
            _presetService.SavePreset(_config);
            if (!PresetNames.Contains(_config.PresetName))
                PresetNames.Add(_config.PresetName);
            StatusMessage = $"Preset '{_config.PresetName}' disimpan.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Gagal menyimpan preset: {ex.Message}";
        }
    }

    private void ImportPreset()
    {
        var dlg = new OpenFileDialog
        {
            Filter = "JSON Preset (*.json)|*.json",
            Title = "Impor Preset Pedestal LRB"
        };
        if (dlg.ShowDialog() != true)
            return;

        try
        {
            _config = _presetService.ImportFromFile(dlg.FileName);
            RefreshAllProperties();
            StatusMessage = $"Preset diimpor dari {dlg.FileName}.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Gagal impor: {ex.Message}";
        }
    }

    private void ExportPreset()
    {
        var dlg = new SaveFileDialog
        {
            Filter = "JSON Preset (*.json)|*.json",
            FileName = $"{_config.PresetName}.json",
            Title = "Ekspor Preset Pedestal LRB"
        };
        if (dlg.ShowDialog() != true)
            return;

        try
        {
            _presetService.ExportToFile(_config, dlg.FileName);
            StatusMessage = $"Preset diekspor ke {dlg.FileName}.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Gagal ekspor: {ex.Message}";
        }
    }

    private void ResetDefault()
    {
        _config = PedestalLrbRebarConfig.CreateHbr2P147SDefault();
        RefreshAllProperties();
        StatusMessage = "Parameter dikembalikan ke default HBR2-PedestalLRB-P147S.";
    }

    private void OnBuild()
    {
        BuildRequested?.Invoke(this, EventArgs.Empty);
    }

    private void RefreshAllProperties()
    {
        LoadMarkConfigItems();
        Recalculate();
        OnPropertyChanged(string.Empty);
    }

    private void LoadMarkConfigItems()
    {
        MarkConfigItemViewModel.LoadInto(
            MarkConfigItems,
            _config.MarkConfigs,
            PedestalLrbRebarConfig.CreateDefaultMarkConfigs(),
            OnMarkConfigChanged);
    }

    private void OnMarkConfigChanged()
    {
        _config.MarkConfigs = MarkConfigItemViewModel.ToDictionary(MarkConfigItems);
        Recalculate();
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
