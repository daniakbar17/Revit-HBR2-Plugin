using System.Windows;
using BoredpileRebarBuilder.Pierhead.Models;

namespace BoredpileRebarBuilder.Pierhead.UI;

public partial class PierheadBuilderWindow : Window
{
    private readonly PierheadBuilderViewModel _viewModel;

    public PierheadRebarConfig ResultConfig { get; private set; }
    public string? BatchCsvPath { get; private set; }
    public bool RunBatchCsvRequested { get; private set; }

    public PierheadBuilderWindow(
        IReadOnlyList<PierheadGeometryInfo> pierheads,
        PierheadRebarConfig? initialConfig = null)
    {
        InitializeComponent();

        PierheadRebarConfig seedConfig = initialConfig ?? PierheadRebarConfig.CreateHbr2P147SDefault();
        _viewModel = new PierheadBuilderViewModel(pierheads, seedConfig);
        ResultConfig = _viewModel.BuildFinalConfig();
        DataContext = _viewModel;
    }

    private void BuildButton_Click(object sender, RoutedEventArgs e)
    {
        ResultConfig = _viewModel.BuildFinalConfig();
        BatchCsvPath = _viewModel.BatchCsvPath;
        RunBatchCsvRequested = false;
        DialogResult = true;
        Close();
    }

    private void RunBatchCsvButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_viewModel.BatchCsvPath))
            return;

        ResultConfig = _viewModel.BuildFinalConfig();
        BatchCsvPath = _viewModel.BatchCsvPath;
        RunBatchCsvRequested = true;
        DialogResult = true;
        Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        RunBatchCsvRequested = false;
        DialogResult = false;
        Close();
    }
}
