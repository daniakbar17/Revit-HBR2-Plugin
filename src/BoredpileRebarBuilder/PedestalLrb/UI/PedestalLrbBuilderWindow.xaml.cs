using System.Windows;
using BoredpileRebarBuilder.PedestalLrb.Models;

namespace BoredpileRebarBuilder.PedestalLrb.UI;

public partial class PedestalLrbBuilderWindow : Window
{
    private readonly PedestalLrbBuilderViewModel _viewModel;

    public PedestalLrbBuilderWindow(
        IReadOnlyList<PedestalLrbGeometryInfo> pedestals,
        PedestalLrbRebarConfig initialConfig)
    {
        InitializeComponent();
        _viewModel = new PedestalLrbBuilderViewModel(pedestals, initialConfig);
        _viewModel.BuildRequested += OnBuildRequested;
        DataContext = _viewModel;
    }

    public PedestalLrbRebarConfig ResultConfig => _viewModel.Config;

    private void OnBuildRequested(object? sender, EventArgs e)
    {
        DialogResult = true;
        Close();
    }
}
