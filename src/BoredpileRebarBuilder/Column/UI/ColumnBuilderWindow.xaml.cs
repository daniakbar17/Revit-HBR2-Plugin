using System.Windows;
using BoredpileRebarBuilder.Column.Models;
using BoredpileRebarBuilder.Models;

namespace BoredpileRebarBuilder.Column.UI;

public partial class ColumnBuilderWindow : Window
{
    private readonly ColumnBuilderViewModel _viewModel;

    public ColumnRebarConfig ResultConfig { get; private set; }

    public ColumnBuilderWindow(
        IReadOnlyList<ColumnGeometryInfo> columns,
        DocumentRebarCatalog catalog,
        ColumnRebarConfig initialConfig)
    {
        InitializeComponent();

        ColumnRebarConfig seedConfig = initialConfig ?? ColumnRebarConfig.CreateHbr2P147SDefault();
        _viewModel = new ColumnBuilderViewModel(columns, catalog, seedConfig);
        ResultConfig = _viewModel.BuildFinalConfig();
        DataContext = _viewModel;
    }

    private void BuildButton_Click(object sender, RoutedEventArgs e)
    {
        ResultConfig = _viewModel.BuildFinalConfig();
        DialogResult = true;
        Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
