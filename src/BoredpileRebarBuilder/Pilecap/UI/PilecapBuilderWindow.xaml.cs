using System.Windows;
using BoredpileRebarBuilder.Models;
using BoredpileRebarBuilder.Pilecap.Models;

namespace BoredpileRebarBuilder.Pilecap.UI;

public partial class PilecapBuilderWindow : Window
{
    private readonly PilecapBuilderViewModel _viewModel;

    public PilecapRebarConfig ResultConfig => _viewModel.BuildFinalConfig();

    public PilecapBuilderWindow(
        IReadOnlyList<PilecapGeometryInfo> pilecaps,
        DocumentRebarCatalog catalog,
        PilecapRebarConfig initialConfig)
    {
        InitializeComponent();

        PilecapRebarConfig seedConfig = initialConfig ?? PilecapRebarConfig.CreateHbr2P147SDefault();
        _viewModel = new PilecapBuilderViewModel(pilecaps, catalog, seedConfig);
        DataContext = _viewModel;
    }

    private void BuildButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
