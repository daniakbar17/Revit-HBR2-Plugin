using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BoredpileRebarBuilder.BridgeTools.Models;
using Microsoft.Win32;

namespace BoredpileRebarBuilder.BridgeTools.UI;

/// <summary>
/// One editable row of the schedule properties: enabled flag, user-editable header,
/// hidden (filter-only) flag, alignment, width and total mode. Values are written back
/// to the original <see cref="RebarScheduleColumnConfig"/> when the dialog is accepted.
/// </summary>
public sealed class ColumnRowVm : INotifyPropertyChanged
{
    private static readonly ComboItem[] AlignmentOptionItems =
    [
        new(ScheduleColumnAlignment.Left, "Kiri"),
        new(ScheduleColumnAlignment.Center, "Tengah"),
        new(ScheduleColumnAlignment.Right, "Kanan")
    ];

    private static readonly ComboItem[] TotalOptionItems =
    [
        new(ScheduleTotalMode.None, "Tidak ada"),
        new(ScheduleTotalMode.Totals, "Hitung Total"),
        new(ScheduleTotalMode.Min, "Min"),
        new(ScheduleTotalMode.Max, "Max")
    ];

    private bool _enabled;
    private bool _isHidden;
    private string _header;
    private double _widthMm;
    private ScheduleColumnAlignment _alignment;
    private ScheduleTotalMode _totalMode;

    public ColumnRowVm(RebarScheduleColumnConfig source, string defaultHeader)
    {
        Source = source;
        _enabled = source.Enabled;
        _isHidden = source.IsHidden;
        _header = source.Header;
        _widthMm = source.WidthMm;
        _alignment = source.Alignment;
        _totalMode = source.TotalMode;
        DefaultHeader = string.IsNullOrWhiteSpace(defaultHeader) ? source.Header : defaultHeader;
    }

    public RebarScheduleColumnConfig Source { get; }

    public RebarScheduleColumnKey Key => Source.Key;

    /// <summary>Header shipped with the add-in, restored by "Reset Default".</summary>
    public string DefaultHeader { get; }

    /// <summary>Muted internal type tag shown at the right of the column row.</summary>
    public string KeyLabel => DescribeKey(Key);

    public bool IsNativeShape => Key == RebarScheduleColumnKey.BendingDetailNative;

    /// <summary>Perataan dan total combo entries, shared by every row.</summary>
    public IReadOnlyList<ComboItem> AlignmentChoices => AlignmentOptionItems;

    public IReadOnlyList<ComboItem> TotalChoices => TotalOptionItems;

    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value)
            {
                return;
            }

            _enabled = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Keeps the column in the configuration (e.g. so Revit can still filter by
    /// <c>Partition</c>) while excluding it from the printed schedule / exported file.
    /// </summary>
    public bool IsHidden
    {
        get => _isHidden;
        set
        {
            if (_isHidden == value)
            {
                return;
            }

            _isHidden = value;
            OnPropertyChanged();
        }
    }

    public string Header
    {
        get => _header;
        set
        {
            string text = value ?? string.Empty;
            if (string.Equals(_header, text, StringComparison.Ordinal))
            {
                return;
            }

            _header = text;
            OnPropertyChanged();
        }
    }

    /// <summary>Column width in paper-space millimetres (validated to 10..150 mm).</summary>
    public double WidthMm
    {
        get => _widthMm;
        set
        {
            if (_widthMm.Equals(value))
            {
                return;
            }

            _widthMm = value;
            OnPropertyChanged();
        }
    }

    public ScheduleColumnAlignment Alignment
    {
        get => _alignment;
        set
        {
            if (_alignment == value)
            {
                return;
            }

            _alignment = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(AlignmentOption));
        }
    }

    public ScheduleTotalMode TotalMode
    {
        get => _totalMode;
        set
        {
            if (_totalMode == value)
            {
                return;
            }

            _totalMode = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(TotalOption));
        }
    }

    /// <summary>Selected entry of the "Perataan" combo in the Format tab.</summary>
    public ComboItem AlignmentOption
    {
        get => AlignmentOptionItems.FirstOrDefault(
                   item => item.Value is ScheduleColumnAlignment value && value == _alignment)
               ?? AlignmentOptionItems[0];
        set
        {
            ScheduleColumnAlignment next =
                value is not null && value.Value is ScheduleColumnAlignment parsed
                    ? parsed
                    : ScheduleColumnAlignment.Left;

            Alignment = next;
        }
    }

    /// <summary>Selected entry of the "Total" combo in the Format tab.</summary>
    public ComboItem TotalOption
    {
        get => TotalOptionItems.FirstOrDefault(
                   item => item.Value is ScheduleTotalMode value && value == _totalMode)
               ?? TotalOptionItems[0];
        set
        {
            ScheduleTotalMode next =
                value is not null && value.Value is ScheduleTotalMode parsed
                    ? parsed
                    : ScheduleTotalMode.None;

            TotalMode = next;
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private static string DescribeKey(RebarScheduleColumnKey key) => key switch
    {
        RebarScheduleColumnKey.RowNumber => "Row Number",
        RebarScheduleColumnKey.HostMark => "Host Mark",
        RebarScheduleColumnKey.Partition => "Partition",
        RebarScheduleColumnKey.RebarNumber => "Bar Number",
        RebarScheduleColumnKey.BarDiameter => "Bar Diameter",
        RebarScheduleColumnKey.ShapeCode => "Shape Code",
        RebarScheduleColumnKey.BendingDetailNative => "Bending Detail",
        RebarScheduleColumnKey.Quantity => "Quantity",
        RebarScheduleColumnKey.DimA => "Dim A",
        RebarScheduleColumnKey.DimB => "Dim B",
        RebarScheduleColumnKey.DimC => "Dim C",
        RebarScheduleColumnKey.DimD => "Dim D",
        RebarScheduleColumnKey.DimE => "Dim E",
        RebarScheduleColumnKey.BarLengthMm => "Cut Length",
        RebarScheduleColumnKey.TotalLengthM => "Total Length",
        RebarScheduleColumnKey.UnitWeightKgPerM => "Unit Weight",
        RebarScheduleColumnKey.TotalWeightKg => "Total Weight",
        RebarScheduleColumnKey.Comments => "Comments",
        RebarScheduleColumnKey.BarType => "Tipe Besi",
        RebarScheduleColumnKey.SpacingMm => "Spasi",
        RebarScheduleColumnKey.DimF => "Dimensi F",
        _ => key.ToString()
    };
}

/// <summary>
/// Options dialog for the rebar schedule / bar bending schedule (BBS): scope, columns,
/// filters, sorting and grouping, per-column formatting, native Revit schedule and file export.
/// </summary>
public partial class RebarScheduleDialog : Window
{
    private const string FallbackScheduleName = "Jadwal Pembesian (BBS)";
    private const int FilterRowCount = 3;
    private const int SortRowCount = 3;
    private const double MinColumnWidthMm = 10.0;
    private const double MaxColumnWidthMm = 150.0;

    private readonly RebarScheduleOptions _options;
    private readonly int _selectionCount;
    private readonly ObservableCollection<ColumnRowVm> _columns = [];
    private readonly List<FilterRowUi> _filterRows = [];
    private readonly List<SortRowUi> _sortRows = [];
    private readonly Dictionary<RebarScheduleColumnKey, string> _defaultHeaders;

    private Control? _firstInvalidField;

    public RebarScheduleDialog(RebarScheduleOptions options, int selectionCount)
    {
        InitializeComponent();

        _options = options ?? throw new ArgumentNullException(nameof(options));
        _selectionCount = Math.Max(0, selectionCount);

        _defaultHeaders = RebarScheduleOptions.CreateDefaultColumns()
            .ToDictionary(column => column.Key, column => column.Header);

        BuildColumnRows();
        ColumnsList.ItemsSource = _columns;
        FormatList.ItemsSource = _columns;

        PopulateScopes();
        PopulateExportFormats();
        PopulateFilterRows();
        PopulateSortRows();
        PopulateValues();

        UpdateSubtitle();
    }

    /// <summary>One "Filter n" row of the Filter tab.</summary>
    private sealed record FilterRowUi(ComboBox Column, ComboBox Operator, TextBox Value);

    /// <summary>One "Urutan n" level of the "Urutan &amp; Grup" tab.</summary>
    private sealed record SortRowUi(
        ComboBox Column,
        ComboBox Direction,
        CheckBox Header,
        CheckBox Footer,
        CheckBox BlankLine);

    // ---------------------------------------------------------------- population

    /// <summary>
    /// Rebuilds the editable rows from <see cref="RebarScheduleOptions.Columns"/>, repairing
    /// duplicates and missing keys so every available column is always shown.
    /// </summary>
    private void BuildColumnRows()
    {
        List<RebarScheduleColumnConfig> columns = NormalizeColumns(_options.Columns);
        _options.Columns = columns;

        _columns.Clear();
        foreach (RebarScheduleColumnConfig column in columns)
        {
            string defaultHeader = _defaultHeaders.TryGetValue(column.Key, out string? header)
                ? header
                : column.Header;

            _columns.Add(new ColumnRowVm(column, defaultHeader));
        }
    }

    private static List<RebarScheduleColumnConfig> NormalizeColumns(
        IReadOnlyList<RebarScheduleColumnConfig>? source)
    {
        List<RebarScheduleColumnConfig> defaults = RebarScheduleOptions.CreateDefaultColumns();
        List<RebarScheduleColumnConfig> result = [];
        HashSet<RebarScheduleColumnKey> seen = [];

        if (source is not null)
        {
            foreach (RebarScheduleColumnConfig? column in source)
            {
                if (column is null || !seen.Add(column.Key))
                {
                    continue;
                }

                result.Add(column);
            }
        }

        foreach (RebarScheduleColumnConfig fallback in defaults)
        {
            if (seen.Add(fallback.Key))
            {
                result.Add(new RebarScheduleColumnConfig
                {
                    Key = fallback.Key,
                    Header = fallback.Header,
                    Enabled = fallback.Enabled,
                    IsHidden = fallback.IsHidden,
                    Order = fallback.Order,
                    WidthMm = fallback.WidthMm,
                    Alignment = fallback.Alignment,
                    TotalMode = fallback.TotalMode
                });
            }
        }

        result.Sort(static (left, right) =>
        {
            int byOrder = left.Order.CompareTo(right.Order);
            return byOrder != 0 ? byOrder : left.Key.CompareTo(right.Key);
        });

        return result;
    }

    private void PopulateScopes()
    {
        List<ComboItem> items =
        [
            new(ScheduleScope.EntireProject, "Seluruh Proyek"),
            new(ScheduleScope.ActiveView, "View Aktif"),
            new(ScheduleScope.SelectedElements, "Elemen Terpilih")
        ];

        ScopeCombo.ItemsSource = items;
        ScopeCombo.SelectedItem =
            items.FirstOrDefault(item => item.Value is ScheduleScope scope && scope == _options.Scope)
            ?? items[1];
    }

    private void PopulateExportFormats()
    {
        List<ComboItem> items =
        [
            new(ScheduleExportFormat.None, "Tidak perlu export file"),
            new(ScheduleExportFormat.ExcelXlsx, "Excel (.xlsx), 2 sheet + ringkasan berat"),
            new(ScheduleExportFormat.Csv, "CSV (.csv), UTF-8 untuk Excel"),
            new(ScheduleExportFormat.HtmlPrintable, "HTML Siap Cetak / PDF (.html) dengan gambar bentuk SVG")
        ];

        ExportFormatCombo.ItemsSource = items;
        ExportFormatCombo.SelectedItem =
            items.FirstOrDefault(item => item.Value is ScheduleExportFormat format && format == _options.ExportFormat)
            ?? items[0];
    }

    private void PopulateFilterRows()
    {
        List<ComboItem> columns = BuildColumnPickerItems();

        List<ComboItem> operators =
        [
            new(ScheduleFilterOperator.None, "(Tanpa Filter)"),
            new(ScheduleFilterOperator.Equals, "Sama dengan (=)"),
            new(ScheduleFilterOperator.NotEquals, "Tidak sama (!=)"),
            new(ScheduleFilterOperator.Contains, "Mengandung"),
            new(ScheduleFilterOperator.NotContains, "Tidak mengandung"),
            new(ScheduleFilterOperator.BeginsWith, "Diawali"),
            new(ScheduleFilterOperator.GreaterThan, "Lebih besar (>)"),
            new(ScheduleFilterOperator.GreaterOrEqual, "Lebih besar / sama (>=)"),
            new(ScheduleFilterOperator.LessThan, "Lebih kecil (<)"),
            new(ScheduleFilterOperator.LessOrEqual, "Lebih kecil / sama (<=)")
        ];

        ComboItem defaultColumn = columns.FirstOrDefault(
            item => item.Value is RebarScheduleColumnKey key && key == RebarScheduleColumnKey.Partition)
            ?? columns[0];

        ComboBox[] columnCombos = [Filter1Column, Filter2Column, Filter3Column];
        ComboBox[] operatorCombos = [Filter1Operator, Filter2Operator, Filter3Operator];
        TextBox[] valueBoxes = [Filter1Value, Filter2Value, Filter3Value];

        for (int i = 0; i < FilterRowCount; i++)
        {
            ComboBox columnCombo = columnCombos[i];
            ComboBox operatorCombo = operatorCombos[i];
            TextBox valueBox = valueBoxes[i];

            columnCombo.ItemsSource = columns;
            columnCombo.SelectedItem = defaultColumn;

            operatorCombo.ItemsSource = operators;
            operatorCombo.SelectedItem = operators[0];

            valueBox.Text = string.Empty;
            valueBox.IsEnabled = false;

            _filterRows.Add(new FilterRowUi(columnCombo, operatorCombo, valueBox));
        }

        IReadOnlyList<ScheduleFilterRule>? saved = _options.Filters;

        if (saved is not null)
        {
            for (int i = 0; i < FilterRowCount && i < saved.Count; i++)
            {
                ScheduleFilterRule? rule = saved[i];
                if (rule is null)
                {
                    continue;
                }

                object? rawColumn = rule.Column;
                if (rawColumn is RebarScheduleColumnKey key)
                {
                    ComboItem? match = columns.FirstOrDefault(
                        item => item.Value is RebarScheduleColumnKey other && other == key);

                    if (match is not null)
                    {
                        _filterRows[i].Column.SelectedItem = match;
                    }
                }

                ComboItem? operatorItem = operators.FirstOrDefault(
                    item => item.Value is ScheduleFilterOperator op && op == rule.Operator);

                if (operatorItem is not null)
                {
                    _filterRows[i].Operator.SelectedItem = operatorItem;
                }

                _filterRows[i].Value.Text = rule.Value ?? string.Empty;
            }
        }

        foreach (FilterRowUi row in _filterRows)
        {
            UpdateFilterRowState(row);
        }
    }

    private void PopulateSortRows()
    {
        List<ComboItem> columns = BuildColumnPickerItems();
        columns.Insert(0, new ComboItem(null!, "(Tidak diurutkan)"));

        List<ComboItem> directions =
        [
            new(true, "Naik (A-Z / 0-9)"),
            new(false, "Turun (Z-A / 9-0)")
        ];

        ComboBox[] columnCombos = [Sort1Column, Sort2Column, Sort3Column];
        ComboBox[] directionCombos = [Sort1Direction, Sort2Direction, Sort3Direction];
        CheckBox[] headerChecks = [Sort1Header, Sort2Header, Sort3Header];
        CheckBox[] footerChecks = [Sort1Footer, Sort2Footer, Sort3Footer];
        CheckBox[] blankChecks = [Sort1Blank, Sort2Blank, Sort3Blank];

        for (int i = 0; i < SortRowCount; i++)
        {
            columnCombos[i].ItemsSource = columns;
            columnCombos[i].SelectedItem = columns[0];

            directionCombos[i].ItemsSource = directions;
            directionCombos[i].SelectedItem = directions[0];

            headerChecks[i].IsChecked = false;
            footerChecks[i].IsChecked = false;
            blankChecks[i].IsChecked = false;

            _sortRows.Add(new SortRowUi(
                columnCombos[i],
                directionCombos[i],
                headerChecks[i],
                footerChecks[i],
                blankChecks[i]));
        }

        IReadOnlyList<ScheduleSortRule>? saved = _options.SortRules;

        if (saved is null)
        {
            return;
        }

        for (int i = 0; i < SortRowCount && i < saved.Count; i++)
        {
            ScheduleSortRule? rule = saved[i];
            if (rule is null)
            {
                continue;
            }

            object? rawColumn = rule.Column;
            if (rawColumn is RebarScheduleColumnKey key)
            {
                ComboItem? match = columns.FirstOrDefault(
                    item => item.Value is RebarScheduleColumnKey other && other == key);

                if (match is not null)
                {
                    _sortRows[i].Column.SelectedItem = match;
                }
            }

            ComboItem? directionItem = directions.FirstOrDefault(
                item => item.Value is bool ascending && ascending == rule.Ascending);

            if (directionItem is not null)
            {
                _sortRows[i].Direction.SelectedItem = directionItem;
            }

            _sortRows[i].Header.IsChecked = rule.ShowHeader;
            _sortRows[i].Footer.IsChecked = rule.ShowFooter;
            _sortRows[i].BlankLine.IsChecked = rule.BlankLine;
        }
    }

    /// <summary>
    /// All schedule columns with clear Indonesian / Revit labels, in the default
    /// table order first so the picker reads like the printed schedule.
    /// </summary>
    private static List<ComboItem> BuildColumnPickerItems()
    {
        List<ComboItem> items = [];
        HashSet<RebarScheduleColumnKey> seen = [];

        foreach (RebarScheduleColumnConfig column in RebarScheduleOptions.CreateDefaultColumns())
        {
            if (seen.Add(column.Key))
            {
                items.Add(new ComboItem(column.Key, DescribeColumn(column.Key)));
            }
        }

        foreach (RebarScheduleColumnKey key in Enum.GetValues<RebarScheduleColumnKey>())
        {
            if (seen.Add(key))
            {
                items.Add(new ComboItem(key, DescribeColumn(key)));
            }
        }

        return items;
    }

    private static string DescribeColumn(RebarScheduleColumnKey key) => key switch
    {
        RebarScheduleColumnKey.RowNumber => "No. Baris",
        RebarScheduleColumnKey.HostMark => "Elemen (Mark)",
        RebarScheduleColumnKey.Partition => "Partition",
        RebarScheduleColumnKey.RebarNumber => "Kode Besi",
        RebarScheduleColumnKey.BarDiameter => "Diameter Besi (mm)",
        RebarScheduleColumnKey.ShapeCode => "Kode Bentuk",
        RebarScheduleColumnKey.BendingDetailNative => "Gambar Bentuk (Native)",
        RebarScheduleColumnKey.Quantity => "Jumlah Batang",
        RebarScheduleColumnKey.DimA => "Dimensi A (mm)",
        RebarScheduleColumnKey.DimB => "Dimensi B (mm)",
        RebarScheduleColumnKey.DimC => "Dimensi C (mm)",
        RebarScheduleColumnKey.DimD => "Dimensi D (mm)",
        RebarScheduleColumnKey.DimE => "Dimensi E (mm)",
        RebarScheduleColumnKey.DimF => "Dimensi F (mm)",
        RebarScheduleColumnKey.BarLengthMm => "Panjang Potong (mm)",
        RebarScheduleColumnKey.TotalLengthM => "Total Panjang (m)",
        RebarScheduleColumnKey.UnitWeightKgPerM => "Berat per Meter (kg/m)",
        RebarScheduleColumnKey.TotalWeightKg => "Total Berat (kg)",
        RebarScheduleColumnKey.Comments => "Catatan",
        RebarScheduleColumnKey.BarType => "Tipe Besi",
        RebarScheduleColumnKey.SpacingMm => "Spasi (mm)",
        _ => key.ToString()
    };

    private void PopulateValues()
    {
        ScheduleNameBox.Text = _options.ScheduleName;

        GroupCheck.IsChecked = _options.GroupByHostAndBar;
        GrandTotalCheck.IsChecked = _options.ShowGrandTotals;

        CreateRevitScheduleCheck.IsChecked = _options.CreateRevitSchedule;
        OpenScheduleCheck.IsChecked = _options.OpenScheduleAfterCreate;

        ExportPathBox.Text = _options.ExportFilePath;

        UpdateScopeHint();
        UpdateOutputState();
    }

    private void UpdateSubtitle()
    {
        SubtitleText.Text = "Atur kolom, filter, urutan, dan format tabel jadwal pembesian.";
    }

    // ---------------------------------------------------------------- section state

    private void UpdateScopeHint()
    {
        if (ScopeHint is null)
        {
            return;
        }

        ScheduleScope scope = GetEnumValue(ScopeCombo, ScheduleScope.ActiveView);

        ScopeHint.Text = scope switch
        {
            ScheduleScope.EntireProject =>
                "Membaca seluruh tulangan Structural Rebar di model. Gunakan untuk rekap total proyek.",

            ScheduleScope.SelectedElements =>
                _selectionCount == 0
                    ? "Belum ada elemen dipilih. Pilih elemen beton di model, atau ubah cakupan ke View Aktif."
                    : $"Hanya tulangan di dalam {_selectionCount} elemen yang sedang dipilih.",

            _ => "Hanya tulangan yang terlihat di view aktif. Paling cepat untuk satu potongan atau denah."
        };
    }

    private void UpdateOutputState()
    {
        bool createNative = CreateRevitScheduleCheck.IsChecked == true;
        OpenScheduleCheck.IsEnabled = createNative;

        ScheduleExportFormat format = GetEnumValue(ExportFormatCombo, ScheduleExportFormat.None);
        bool hasExport = format != ScheduleExportFormat.None;

        ExportPathPanel.Visibility = hasExport ? Visibility.Visible : Visibility.Collapsed;

        if (hasExport && string.IsNullOrWhiteSpace(ExportPathBox.Text))
        {
            ExportPathBox.Text = BuildSuggestedPath(format);
        }
    }

    private void Scope_Changed(object sender, SelectionChangedEventArgs e) => UpdateScopeHint();

    private void Output_Changed(object sender, RoutedEventArgs e) => UpdateOutputState();

    private void ExportFormat_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (ExportFormatCombo is null || ExportPathPanel is null || ExportPathBox is null)
        {
            return;
        }

        ScheduleExportFormat format = GetEnumValue(ExportFormatCombo, ScheduleExportFormat.None);

        if (format != ScheduleExportFormat.None && !string.IsNullOrWhiteSpace(ExportPathBox.Text))
        {
            ExportPathBox.Text = SwapExtension(ExportPathBox.Text, GetFileParts(format).Extension);
        }

        UpdateOutputState();
    }

    // ---------------------------------------------------------------- filter rows

    private void FilterOperator_Changed(object sender, SelectionChangedEventArgs e)
    {
        foreach (FilterRowUi row in _filterRows)
        {
            if (ReferenceEquals(row.Operator, sender))
            {
                UpdateFilterRowState(row);
                return;
            }
        }
    }

    private static void UpdateFilterRowState(FilterRowUi row)
    {
        bool active = row.Operator.SelectedItem is ComboItem { Value: ScheduleFilterOperator op }
                      && op != ScheduleFilterOperator.None;

        row.Value.IsEnabled = active;
    }

    private void ClearFilters_Click(object sender, RoutedEventArgs e)
    {
        ResetValidation();

        foreach (FilterRowUi row in _filterRows)
        {
            row.Operator.SelectedIndex = 0;
            row.Value.Text = string.Empty;
            UpdateFilterRowState(row);
        }
    }

    // ---------------------------------------------------------------- column list actions

    private void MoveUp_Click(object sender, RoutedEventArgs e) => MoveSelectedColumn(-1);

    private void MoveDown_Click(object sender, RoutedEventArgs e) => MoveSelectedColumn(1);

    private void MoveSelectedColumn(int offset)
    {
        ResetValidation();

        int index = ColumnsList.SelectedIndex;
        if (index < 0)
        {
            ShowValidation("Pilih dulu salah satu baris kolom, lalu gunakan ▲ Naik atau ▼ Turun.");
            return;
        }

        int target = index + offset;
        if (target < 0 || target >= _columns.Count)
        {
            return;
        }

        _columns.Move(index, target);
        ColumnsList.SelectedIndex = target;
        ColumnsList.ScrollIntoView(ColumnsList.SelectedItem);
    }

    private void ResetColumns_Click(object sender, RoutedEventArgs e)
    {
        ResetValidation();

        List<RebarScheduleColumnConfig> defaults = RebarScheduleOptions.CreateDefaultColumns();
        _options.Columns = defaults;

        _columns.Clear();
        foreach (RebarScheduleColumnConfig column in defaults)
        {
            _columns.Add(new ColumnRowVm(column, column.Header));
        }

        if (_columns.Count > 0)
        {
            ColumnsList.SelectedIndex = 0;
        }
    }

    // ---------------------------------------------------------------- export path

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        ScheduleExportFormat format = GetEnumValue(ExportFormatCombo, ScheduleExportFormat.None);
        if (format == ScheduleExportFormat.None)
        {
            return;
        }

        (string extension, string filter) = GetFileParts(format);

        SaveFileDialog dialog = new()
        {
            Title = "Simpan file schedule",
            Filter = filter,
            DefaultExt = extension,
            AddExtension = true,
            OverwritePrompt = true,
            FileName = BuildSuggestedFileName(extension)
        };

        string? directory = TryGetDirectory(ExportPathBox.Text);
        if (directory is not null)
        {
            dialog.InitialDirectory = directory;
        }

        if (dialog.ShowDialog(this) == true)
        {
            ExportPathBox.Text = dialog.FileName;
        }
    }

    private string BuildSuggestedPath(ScheduleExportFormat format)
    {
        string fileName = BuildSuggestedFileName(GetFileParts(format).Extension);
        string directory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        return string.IsNullOrWhiteSpace(directory) ? fileName : Path.Combine(directory, fileName);
    }

    private string BuildSuggestedFileName(string extension)
    {
        string name = (ScheduleNameBox.Text ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            name = FallbackScheduleName;
        }

        foreach (char invalid in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(invalid, '-');
        }

        name = name.Trim().TrimEnd('.');
        if (name.Length == 0)
        {
            name = FallbackScheduleName;
        }

        return $"{name}.{extension}";
    }

    private static string SwapExtension(string path, string extension)
    {
        string trimmed = path.Trim();
        if (trimmed.Length == 0)
        {
            return trimmed;
        }

        try
        {
            string? current = Path.GetExtension(trimmed);
            if (!string.IsNullOrEmpty(current)
                && (current.Equals(".xlsx", StringComparison.OrdinalIgnoreCase)
                    || current.Equals(".csv", StringComparison.OrdinalIgnoreCase)
                    || current.Equals(".html", StringComparison.OrdinalIgnoreCase)
                    || current.Equals(".htm", StringComparison.OrdinalIgnoreCase)))
            {
                return Path.ChangeExtension(trimmed, extension);
            }

            if (string.IsNullOrEmpty(current))
            {
                return $"{trimmed}.{extension}";
            }
        }
        catch (ArgumentException)
        {
            // Free-typed invalid path: leave the text as the user wrote it.
        }

        return trimmed;
    }

    private static string? TryGetDirectory(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        try
        {
            string? directory = Path.GetDirectoryName(Path.GetFullPath(path.Trim()));
            return string.IsNullOrWhiteSpace(directory) ? null : directory;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static (string Extension, string Filter) GetFileParts(ScheduleExportFormat format) => format switch
    {
        ScheduleExportFormat.ExcelXlsx =>
            ("xlsx", "Excel Workbook (*.xlsx)|*.xlsx"),
        ScheduleExportFormat.Csv =>
            ("csv", "CSV UTF-8 (*.csv)|*.csv"),
        ScheduleExportFormat.HtmlPrintable =>
            ("html", "Halaman Web Siap Cetak (*.html)|*.html|Semua File (*.*)|*.*"),
        _ =>
            (string.Empty, "Semua File (*.*)|*.*")
    };

    // ---------------------------------------------------------------- submit

    private void Run_Click(object sender, RoutedEventArgs e)
    {
        ResetValidation();

        List<string> problems = [];

        ScheduleScope scope = GetEnumValue(ScopeCombo, ScheduleScope.ActiveView);
        ScheduleExportFormat format = GetEnumValue(ExportFormatCombo, ScheduleExportFormat.None);

        string scheduleName = (ScheduleNameBox.Text ?? string.Empty).Trim();
        string exportPath = (ExportPathBox.Text ?? string.Empty).Trim();

        bool createNative = CreateRevitScheduleCheck.IsChecked == true;
        bool openAfterCreate = OpenScheduleCheck.IsChecked == true;
        bool hasExport = format != ScheduleExportFormat.None;

        int visibleColumns = _columns.Count(column => column.Enabled && !column.IsHidden);

        if (visibleColumns == 0)
        {
            MarkInvalid(ColumnsList);
            problems.Add("Pilih minimal satu kolom tabel. Centang kolom yang ingin ditampilkan dan jangan sembunyikan semuanya.");
        }

        if (!createNative && !hasExport)
        {
            problems.Add("Pilih minimal satu output: buat Rebar Schedule native di Revit atau pilih format export file.");
        }

        if (createNative && scheduleName.Length == 0)
        {
            MarkInvalid(ScheduleNameBox);
            problems.Add("Nama Schedule tidak boleh kosong karena Rebar Schedule native akan dibuat.");
        }

        if (hasExport && exportPath.Length == 0)
        {
            MarkInvalid(ExportPathBox);
            problems.Add("Lokasi file export belum diisi. Klik Pilih... untuk menentukan folder dan nama file.");
        }

        if (scope == ScheduleScope.SelectedElements && _selectionCount == 0)
        {
            MarkInvalid(ScopeCombo);
            problems.Add("Cakupan Elemen Terpilih dipilih, tetapi belum ada elemen di model. " +
                         "Pilih elemen terlebih dahulu atau ubah cakupan ke View Aktif.");
        }

        ColumnRowVm? narrowColumn = _columns.FirstOrDefault(
            column => double.IsNaN(column.WidthMm)
                      || column.WidthMm < MinColumnWidthMm
                      || column.WidthMm > MaxColumnWidthMm);

        if (narrowColumn is not null)
        {
            MarkInvalid(FormatList);
            problems.Add($"Lebar kolom '{RowHeader(narrowColumn)}' harus antara " +
                         $"{MinColumnWidthMm:0} dan {MaxColumnWidthMm:0} mm. Perbaiki di tab Format.");
        }

        List<ScheduleFilterRule> filters = [];
        for (int i = 0; i < _filterRows.Count; i++)
        {
            FilterRowUi row = _filterRows[i];
            ScheduleFilterOperator op = GetEnumValue(row.Operator, ScheduleFilterOperator.None);

            if (op == ScheduleFilterOperator.None)
            {
                continue;
            }

            if (row.Column.SelectedItem is not ComboItem { Value: RebarScheduleColumnKey key })
            {
                MarkInvalid(row.Column);
                problems.Add($"Filter {i + 1} belum memilih kolom.");
                continue;
            }

            ColumnRowVm? column = _columns.FirstOrDefault(item => item.Key == key);
            if (column is null || !column.Enabled)
            {
                MarkInvalid(row.Column);
                problems.Add($"Filter {i + 1} memakai kolom '{DescribeColumn(key)}' yang belum dicentang. " +
                             "Aktifkan kolom itu di tab Kolom.");
                continue;
            }

            filters.Add(new ScheduleFilterRule
            {
                Column = key,
                Operator = op,
                Value = (row.Value.Text ?? string.Empty).Trim()
            });
        }

        List<ScheduleSortRule> sortRules = [];
        foreach (SortRowUi row in _sortRows)
        {
            if (row.Column.SelectedItem is not ComboItem { Value: RebarScheduleColumnKey key })
            {
                continue;
            }

            sortRules.Add(new ScheduleSortRule
            {
                Column = key,
                Ascending = row.Direction.SelectedItem is ComboItem { Value: bool ascending } ? ascending : true,
                ShowHeader = row.Header.IsChecked == true,
                ShowFooter = row.Footer.IsChecked == true,
                BlankLine = row.BlankLine.IsChecked == true
            });
        }

        if (problems.Count > 0)
        {
            ShowValidation(string.Join(" ", problems));
            _firstInvalidField?.Focus();
            return;
        }

        if (hasExport)
        {
            exportPath = SwapExtension(exportPath, GetFileParts(format).Extension);
        }

        _options.ScheduleName = scheduleName.Length > 0
            ? scheduleName
            : (string.IsNullOrWhiteSpace(_options.ScheduleName) ? FallbackScheduleName : _options.ScheduleName);

        _options.Scope = scope;
        _options.GroupByHostAndBar = GroupCheck.IsChecked == true;
        _options.ShowGrandTotals = GrandTotalCheck.IsChecked == true;
        _options.CreateRevitSchedule = createNative;
        _options.OpenScheduleAfterCreate = createNative && openAfterCreate;
        _options.ExportFormat = format;
        _options.ExportFilePath = hasExport ? exportPath : _options.ExportFilePath;
        _options.Filters = filters;
        _options.SortRules = sortRules;

        SaveColumns();
        DialogResult = true;
    }

    /// <summary>
    /// Writes the edited headers, enable / hidden flags, alignment, width, total mode and the
    /// new display order back to the option objects and renumbers <c>Order</c> contiguously.
    /// </summary>
    private void SaveColumns()
    {
        List<RebarScheduleColumnConfig> ordered = [];

        foreach (ColumnRowVm row in _columns)
        {
            RebarScheduleColumnConfig config = row.Source;

            string header = (row.Header ?? string.Empty).Trim();
            config.Header = header.Length > 0
                ? header
                : (_defaultHeaders.TryGetValue(config.Key, out string? fallback) ? fallback : config.Header);

            config.Enabled = row.Enabled;
            config.IsHidden = row.IsHidden;
            config.WidthMm = row.WidthMm;
            config.Alignment = row.Alignment;
            config.TotalMode = row.TotalMode;
            ordered.Add(config);
        }

        for (int i = 0; i < ordered.Count; i++)
        {
            ordered[i].Order = i;
        }

        _options.Columns = ordered;
    }

    private string RowHeader(ColumnRowVm row)
    {
        string header = (row.Header ?? string.Empty).Trim();
        return header.Length > 0 ? header : row.KeyLabel;
    }

    // ---------------------------------------------------------------- validation helpers

    private void MarkInvalid(Control control)
    {
        control.BorderBrush = (Brush)FindResource("ErrorBorderBrush");

        if (control is TextBox or ComboBox)
        {
            control.Background = (Brush)FindResource("ErrorPanelBrush");
        }

        _firstInvalidField ??= control;
    }

    private void ShowValidation(string message)
    {
        ValidationText.Text = message;
        ValidationPanel.Visibility = Visibility.Visible;
    }

    private void ResetValidation()
    {
        _firstInvalidField = null;

        ValidationPanel.Visibility = Visibility.Collapsed;
        ValidationText.Text = string.Empty;

        ScheduleNameBox.ClearValue(Control.BorderBrushProperty);
        ScheduleNameBox.ClearValue(Control.BackgroundProperty);
        ExportPathBox.ClearValue(Control.BorderBrushProperty);
        ExportPathBox.ClearValue(Control.BackgroundProperty);
        ScopeCombo.ClearValue(Control.BorderBrushProperty);
        ScopeCombo.ClearValue(Control.BackgroundProperty);
        ColumnsList.ClearValue(Control.BorderBrushProperty);
        FormatList.ClearValue(Control.BorderBrushProperty);

        foreach (FilterRowUi row in _filterRows)
        {
            row.Column.ClearValue(Control.BorderBrushProperty);
            row.Column.ClearValue(Control.BackgroundProperty);
        }
    }

    private static T GetEnumValue<T>(ComboBox combo, T fallback)
        where T : struct, Enum
    {
        return combo.SelectedItem is ComboItem { Value: T value } ? value : fallback;
    }
}
