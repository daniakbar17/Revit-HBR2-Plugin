using System.Windows;
using BoredpileRebarBuilder.Models;

namespace BoredpileRebarBuilder.UI;

public partial class BuilderWindow : Window
{
    private readonly BuilderViewModel _vm;

    public RebarConfig ResultConfig { get; private set; }

    public BuilderWindow(
        IReadOnlyList<PileGeometryInfo> piles,
        DocumentRebarCatalog catalog,
        RebarConfig initialConfig)
    {
        InitializeComponent();

        var seedConfig = initialConfig ?? RebarConfig.CreateHbr2Dia1800Default();
        ResultConfig = seedConfig;

        _vm = new BuilderViewModel(piles, catalog, seedConfig);
        DataContext = _vm;
    }

    private void BuildButton_Click(object sender, RoutedEventArgs e)
    {
        ResultConfig = _vm.ToRebarConfig();
        DialogResult = true;
        Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
