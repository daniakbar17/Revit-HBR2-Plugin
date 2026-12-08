namespace BoredpileRebarBuilder.BridgeTools.Models;

/// <summary>Which rebar the schedule should collect from.</summary>
public enum ScheduleScope
{
    EntireProject = 0,
    ActiveView = 1,
    SelectedElements = 2
}

/// <summary>Optional file export performed right after the schedule is built.</summary>
public enum ScheduleExportFormat
{
    None = 0,
    ExcelXlsx = 1,
    Csv = 2,
    HtmlPrintable = 3
}

/// <summary>Comparison used by one <see cref="ScheduleFilterRule"/>.</summary>
public enum ScheduleFilterOperator
{
    None = 0,
    Equals = 1,
    NotEquals = 2,
    Contains = 3,
    NotContains = 4,
    BeginsWith = 5,
    GreaterThan = 6,
    GreaterOrEqual = 7,
    LessThan = 8,
    LessOrEqual = 9
}

/// <summary>Horizontal alignment of a schedule column.</summary>
public enum ScheduleColumnAlignment
{
    Left = 0,
    Center = 1,
    Right = 2
}

/// <summary>Footer aggregation shown for a schedule column.</summary>
public enum ScheduleTotalMode
{
    None = 0,
    Totals = 1,
    Min = 2,
    Max = 3
}

/// <summary>
/// Stable identifiers for the columns of a bar bending schedule (BBS).
/// Values are persisted in <c>schedule_settings.json</c>, so never renumber them.
/// </summary>
public enum RebarScheduleColumnKey
{
    RowNumber = 0,
    HostMark = 1,
    Partition = 2,
    RebarNumber = 3,
    BarDiameter = 4,
    ShapeCode = 5,
    BendingDetailNative = 6,
    Quantity = 7,
    DimA = 8,
    DimB = 9,
    DimC = 10,
    DimD = 11,
    DimE = 12,
    BarLengthMm = 13,
    TotalLengthM = 14,
    UnitWeightKgPerM = 15,
    TotalWeightKg = 16,
    Comments = 17,
    BarType = 18,
    SpacingMm = 19,
    DimF = 20
}

/// <summary>One row-level filter applied before the schedule is built.</summary>
public sealed class ScheduleFilterRule
{
    public RebarScheduleColumnKey Column { get; set; } = RebarScheduleColumnKey.Partition;

    public ScheduleFilterOperator Operator { get; set; } = ScheduleFilterOperator.None;

    public string Value { get; set; } = string.Empty;
}

/// <summary>
/// One sort (and optional grouping presentation) rule. Rules are applied in
/// list order; the first rule is the primary sort key.
/// </summary>
public sealed class ScheduleSortRule
{
    public RebarScheduleColumnKey Column { get; set; } = RebarScheduleColumnKey.Partition;

    public bool Ascending { get; set; } = true;

    public bool ShowHeader { get; set; } = false;

    public bool ShowFooter { get; set; } = false;

    public bool BlankLine { get; set; } = false;
}

/// <summary>User-tunable presentation settings for a single schedule column.</summary>
public sealed class RebarScheduleColumnConfig
{
    public RebarScheduleColumnKey Key { get; set; }

    public string Header { get; set; } = string.Empty;

    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Enables the column for filtering / grouping without rendering it in the
    /// printed schedule table.
    /// </summary>
    public bool IsHidden { get; set; } = false;

    /// <summary>Display order, lowest first.</summary>
    public int Order { get; set; }

    /// <summary>Column width in paper-space millimetres.</summary>
    public double WidthMm { get; set; } = 25.0;

    /// <summary>Horizontal alignment of the cell content.</summary>
    public ScheduleColumnAlignment Alignment { get; set; } = ScheduleColumnAlignment.Left;

    /// <summary>Footer aggregation rendered for this column.</summary>
    public ScheduleTotalMode TotalMode { get; set; } = ScheduleTotalMode.None;
}

/// <summary>
/// Persisted options for the rebar schedule / bar bending schedule (BBS) generator.
/// </summary>
public sealed class RebarScheduleOptions
{
    /// <summary>
    /// Bumped whenever <see cref="CreateDefaultColumns"/> changes so saved
    /// settings can be migrated to the new default table layout.
    /// </summary>
    public const int CurrentColumnsSchemaVersion = 2;

    public string ScheduleName { get; set; } = "Jadwal Pembesian (BBS)";

    public ScheduleScope Scope { get; set; } = ScheduleScope.ActiveView;

    public bool GroupByHostAndBar { get; set; } = true;

    public bool ShowGrandTotals { get; set; } = true;

    public bool CreateRevitSchedule { get; set; } = true;

    public bool OpenScheduleAfterCreate { get; set; } = true;

    public ScheduleExportFormat ExportFormat { get; set; } = ScheduleExportFormat.None;

    public string ExportFilePath { get; set; } = string.Empty;

    /// <summary>Steel density used for weight calculations (kg/m³).</summary>
    public double SteelDensityKgPerM3 { get; set; } = 7850.0;

    public List<RebarScheduleColumnConfig> Columns { get; set; } = CreateDefaultColumns();

    /// <summary>Row filters applied before grouping and sorting.</summary>
    public List<ScheduleFilterRule> Filters { get; set; } = [];

    /// <summary>Sort rules, applied in order. Empty means the default row order.</summary>
    public List<ScheduleSortRule> SortRules { get; set; } = CreateDefaultSortRules();

    /// <summary>Default sort: partition, then bar diameter.</summary>
    public static List<ScheduleSortRule> CreateDefaultSortRules() =>
    [
        new ScheduleSortRule
        {
            Column = RebarScheduleColumnKey.Partition,
            Ascending = true
        },
        new ScheduleSortRule
        {
            Column = RebarScheduleColumnKey.BarDiameter,
            Ascending = true
        }
    ];

    /// <summary>
    /// Version of the default column layout the saved <see cref="Columns"/>
    /// were based on. Older values are reset to the current defaults on load.
    /// </summary>
    public int ColumnsSchemaVersion { get; set; } = CurrentColumnsSchemaVersion;

    /// <summary>
    /// Returns all <see cref="RebarScheduleColumnKey"/> values in the default
    /// schedule-table order (matching the Revit Schedule Properties layout).
    /// </summary>
    public static List<RebarScheduleColumnConfig> CreateDefaultColumns() =>
    [
        Column(0, RebarScheduleColumnKey.Partition, "Partition", true, 24.0, isHidden: true),
        Column(1, RebarScheduleColumnKey.BarType, "Type", true, 24.0),
        Column(2, RebarScheduleColumnKey.BendingDetailNative, "Bending Detail", true, 48.0,
            alignment: ScheduleColumnAlignment.Center),
        Column(3, RebarScheduleColumnKey.BarDiameter, "Bar Diameter", true, 22.0,
            alignment: ScheduleColumnAlignment.Center),
        Column(4, RebarScheduleColumnKey.SpacingMm, "Spacing", true, 20.0,
            alignment: ScheduleColumnAlignment.Center),
        Column(5, RebarScheduleColumnKey.DimA, "A", true, 16.0,
            alignment: ScheduleColumnAlignment.Right),
        Column(6, RebarScheduleColumnKey.DimB, "B", true, 16.0,
            alignment: ScheduleColumnAlignment.Right),
        Column(7, RebarScheduleColumnKey.DimC, "C", true, 16.0,
            alignment: ScheduleColumnAlignment.Right),
        Column(8, RebarScheduleColumnKey.DimD, "D", true, 16.0,
            alignment: ScheduleColumnAlignment.Right),
        Column(9, RebarScheduleColumnKey.DimE, "E", true, 16.0,
            alignment: ScheduleColumnAlignment.Right),
        Column(10, RebarScheduleColumnKey.DimF, "F", true, 16.0,
            alignment: ScheduleColumnAlignment.Right),
        Column(11, RebarScheduleColumnKey.BarLengthMm, "Bar Length", true, 24.0,
            alignment: ScheduleColumnAlignment.Right),
        Column(12, RebarScheduleColumnKey.Quantity, "Quantity", true, 18.0,
            alignment: ScheduleColumnAlignment.Center,
            totalMode: ScheduleTotalMode.Totals),
        Column(13, RebarScheduleColumnKey.TotalLengthM, "Total Bar Length", true, 26.0,
            alignment: ScheduleColumnAlignment.Right,
            totalMode: ScheduleTotalMode.Totals),
        Column(14, RebarScheduleColumnKey.UnitWeightKgPerM, "Bar Mass per Unit Length", true, 26.0,
            alignment: ScheduleColumnAlignment.Right),
        Column(15, RebarScheduleColumnKey.TotalWeightKg, "Reinforcement Mass", true, 26.0,
            alignment: ScheduleColumnAlignment.Right,
            totalMode: ScheduleTotalMode.Totals),
        Column(16, RebarScheduleColumnKey.RowNumber, "No", false, 12.0,
            alignment: ScheduleColumnAlignment.Center),
        Column(17, RebarScheduleColumnKey.HostMark, "Elemen", false, 24.0),
        Column(18, RebarScheduleColumnKey.RebarNumber, "Kode Besi", false, 20.0),
        Column(19, RebarScheduleColumnKey.ShapeCode, "Bentuk", false, 18.0,
            alignment: ScheduleColumnAlignment.Center),
        Column(20, RebarScheduleColumnKey.Comments, "Catatan", false, 30.0)
    ];

    private static RebarScheduleColumnConfig Column(
        int order,
        RebarScheduleColumnKey key,
        string header,
        bool enabled,
        double widthMm,
        bool isHidden = false,
        ScheduleColumnAlignment alignment = ScheduleColumnAlignment.Left,
        ScheduleTotalMode totalMode = ScheduleTotalMode.None) =>
        new()
        {
            Key = key,
            Header = header,
            Enabled = enabled,
            IsHidden = isHidden,
            Order = order,
            WidthMm = widthMm,
            Alignment = alignment,
            TotalMode = totalMode
        };
}

/// <summary>A single vertex of a 2D bar shape sketch, in millimetres.</summary>
public readonly record struct ShapePoint2D(double X, double Y);

/// <summary>One bar mark (row) of a bar bending schedule.</summary>
public sealed class RebarScheduleRow
{
    public int RowNumber { get; set; }

    public string HostMark { get; set; } = string.Empty;

    public string Partition { get; set; } = string.Empty;

    public string RebarNumber { get; set; } = string.Empty;

    /// <summary>Bar type / role label used by the schedule "Type" column.</summary>
    public string BarType { get; set; } = string.Empty;

    public double BarDiameterMm { get; set; }

    /// <summary>Design spacing between bars (mm), when the bar is distributed.</summary>
    public double? SpacingMm { get; set; }

    public string ShapeCode { get; set; } = string.Empty;

    public int Quantity { get; set; }

    public double? DimAMm { get; set; }

    public double? DimBMm { get; set; }

    public double? DimCMm { get; set; }

    public double? DimDMm { get; set; }

    public double? DimEMm { get; set; }

    public double? DimFMm { get; set; }

    /// <summary>Cutting length of a single bar (mm).</summary>
    public double BarLengthMm { get; set; }

    /// <summary>Quantity × <see cref="BarLengthMm"/> expressed in metres.</summary>
    public double TotalLengthM { get; set; }

    public double UnitWeightKgPerM { get; set; }

    public double TotalWeightKg { get; set; }

    public string Comments { get; set; } = string.Empty;

    /// <summary>Optional polyline describing the bar shape, used by native bending detail views.</summary>
    public List<ShapePoint2D> ShapePoints2D { get; set; } = [];
}

/// <summary>Steel totals for one bar diameter, used by the summary block.</summary>
public sealed record DiameterWeightSummary(
    double DiameterMm,
    int TotalBars,
    double TotalLengthM,
    double TotalWeightKg);

/// <summary>Outcome of one rebar schedule generation run.</summary>
public sealed class RebarScheduleResult
{
    /// <summary>Revit <c>ElementId</c> value of the created schedule, when one was created.</summary>
    public long? CreatedScheduleIdValue { get; set; }

    public string? CreatedScheduleName { get; set; }

    public int RowCount { get; set; }

    public int TotalBars { get; set; }

    public double TotalLengthM { get; set; }

    public double TotalWeightKg { get; set; }

    public string? ExportedFilePath { get; set; }

    public List<string> Notes { get; } = [];

    public List<string> Warnings { get; } = [];
}
