using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Xml.Linq;
using BoredpileRebarBuilder.BridgeTools.Models;

namespace BoredpileRebarBuilder.BridgeTools.Services;

/// <summary>
/// Exports a bar bending schedule (<see cref="RebarScheduleRow"/>) to CSV, native
/// OpenXML <c>.xlsx</c> or a self-contained printable HTML document.
/// </summary>
/// <remarks>
/// This service is deliberately free of any Autodesk.Revit dependency so it can be
/// unit tested and reused outside of Revit. The Excel writer builds the OpenXML
/// package by hand (no external NuGet packages).
/// </remarks>
public static class RebarScheduleExportService
{
    private const string DefaultTitle = "Bar Bending Schedule";

    private static readonly UTF8Encoding Utf8WithBom = new(encoderShouldEmitUTF8Identifier: true);
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private static readonly XNamespace SpreadsheetNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace RelationshipsNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRelationshipsNs = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace ContentTypesNs = "http://schemas.openxmlformats.org/package/2006/content-types";

    // cellXfs indices used throughout the workbook (see BuildStyles).
    private const int StyleNormal = 0;
    private const int StyleHeader = 1;
    private const int StyleTotal = 2;
    private const int StyleInteger = 3;
    private const int StyleTwoDecimals = 4;
    private const int StyleThreeDecimals = 5;
    private const int StyleTrimmedDecimal = 6;
    private const int StyleTotalTwoDecimals = 7;
    private const int StyleTotalInteger = 8;
    private const int StyleTitle = 9;

    /// <summary>
    /// Writes <paramref name="rows"/> to the file configured in <paramref name="options"/>.
    /// </summary>
    /// <returns>The absolute path written, or <c>null</c> when exporting is disabled.</returns>
    public static string? Export(
        IReadOnlyList<RebarScheduleRow> rows,
        RebarScheduleOptions options)
    {
        if (options is null)
        {
            return null;
        }

        if (options.ExportFormat == ScheduleExportFormat.None)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(options.ExportFilePath))
        {
            return null;
        }

        string fullPath = Path.GetFullPath(options.ExportFilePath.Trim());

        string? directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        IReadOnlyList<RebarScheduleRow> safeRows = rows ?? Array.Empty<RebarScheduleRow>();
        IReadOnlyList<ColumnSpec> columns = ResolveColumns(options);

        switch (options.ExportFormat)
        {
            case ScheduleExportFormat.Csv:
                ExportCsv(fullPath, safeRows, columns, options);
                return fullPath;

            case ScheduleExportFormat.ExcelXlsx:
                ExportExcelXlsx(fullPath, safeRows, columns, options);
                return fullPath;

            case ScheduleExportFormat.HtmlPrintable:
                ExportHtml(fullPath, safeRows, columns, options);
                return fullPath;

            default:
                return null;
        }
    }

    // ---------------------------------------------------------------------
    // Column resolution
    // ---------------------------------------------------------------------

    /// <summary>Minimal, dependency-free view of an exportable column.</summary>
    private readonly record struct ColumnSpec(
        RebarScheduleColumnKey Key,
        string Header,
        ScheduleColumnAlignment Alignment,
        double WidthMm);

    private static IReadOnlyList<ColumnSpec> ResolveColumns(RebarScheduleOptions options)
    {
        List<RebarScheduleColumnConfig>? configured = options.Columns?.ToList();
        if (configured is { Count: > 0 })
        {
            var enabled = new List<ColumnSpec>(configured.Count);
            foreach (RebarScheduleColumnConfig column in configured.OrderBy(c => c.Order))
            {
                // A hidden column stays in the configuration because Revit needs it for
                // filtering, but it must never be printed in the CSV / Excel / HTML table.
                if (!column.Enabled || column.IsHidden)
                {
                    continue;
                }

                string header = string.IsNullOrWhiteSpace(column.Header)
                    ? DefaultHeader(column.Key)
                    : column.Header.Trim();

                enabled.Add(new ColumnSpec(column.Key, header, column.Alignment, column.WidthMm));
            }

            if (enabled.Count > 0)
            {
                return enabled;
            }
        }

        // No explicit configuration: fall back to the shipped defaults so columns that are
        // disabled or hidden purely for filtering are not printed here either.
        var defaults = new List<ColumnSpec>();
        var seenKeys = new HashSet<RebarScheduleColumnKey>();

        foreach (RebarScheduleColumnConfig column in RebarScheduleOptions.CreateDefaultColumns())
        {
            if (!column.Enabled || column.IsHidden || !seenKeys.Add(column.Key))
            {
                continue;
            }

            defaults.Add(new ColumnSpec(
                column.Key,
                DefaultHeader(column.Key),
                column.Alignment,
                column.WidthMm));
        }

        // Any key missing from the shipped defaults is still available, in enum order.
        foreach (RebarScheduleColumnKey key in Enum.GetValues<RebarScheduleColumnKey>())
        {
            if (seenKeys.Add(key))
            {
                defaults.Add(new ColumnSpec(
                    key,
                    DefaultHeader(key),
                    ScheduleColumnAlignment.Left,
                    0.0));
            }
        }

        return defaults;
    }

    private static string DefaultHeader(RebarScheduleColumnKey key) => key switch
    {
        RebarScheduleColumnKey.RowNumber => "No.",
        RebarScheduleColumnKey.HostMark => "Mark",
        RebarScheduleColumnKey.Partition => "Partisi",
        RebarScheduleColumnKey.RebarNumber => "No. Besi",
        RebarScheduleColumnKey.ShapeCode => "Kode Bentuk",
        RebarScheduleColumnKey.BendingDetailNative => "Bending Detail",
        RebarScheduleColumnKey.BarDiameter => "\u00D8 (mm)",
        RebarScheduleColumnKey.Quantity => "Jumlah",
        RebarScheduleColumnKey.DimA => "A (mm)",
        RebarScheduleColumnKey.DimB => "B (mm)",
        RebarScheduleColumnKey.DimC => "C (mm)",
        RebarScheduleColumnKey.DimD => "D (mm)",
        RebarScheduleColumnKey.DimE => "E (mm)",
        RebarScheduleColumnKey.BarLengthMm => "Panjang Potong (mm)",
        RebarScheduleColumnKey.TotalLengthM => "Panjang Total (m)",
        RebarScheduleColumnKey.UnitWeightKgPerM => "Berat/m (kg)",
        RebarScheduleColumnKey.TotalWeightKg => "Berat Total (kg)",
        RebarScheduleColumnKey.Comments => "Keterangan",
        RebarScheduleColumnKey.BarType => "Tipe Besi",
        RebarScheduleColumnKey.SpacingMm => "Spasi (mm)",
        RebarScheduleColumnKey.DimF => "F (mm)",
        _ => key.ToString()
    };

    // ---------------------------------------------------------------------
    // Shared cell formatting
    // ---------------------------------------------------------------------

    /// <summary>Plain-text rendering of a cell (used by CSV, Excel text cells and HTML).</summary>
    private static string FormatText(RebarScheduleColumnKey key, RebarScheduleRow row)
    {
        switch (key)
        {
            case RebarScheduleColumnKey.RowNumber:
                return row.RowNumber.ToString(CultureInfo.InvariantCulture);

            case RebarScheduleColumnKey.HostMark:
                return row.HostMark?.Trim() ?? string.Empty;

            case RebarScheduleColumnKey.Partition:
                return row.Partition?.Trim() ?? string.Empty;

            case RebarScheduleColumnKey.RebarNumber:
                return row.RebarNumber?.Trim() ?? string.Empty;

            case RebarScheduleColumnKey.ShapeCode:
                return row.ShapeCode?.Trim() ?? string.Empty;

            case RebarScheduleColumnKey.BendingDetailNative:
                // CSV/Excel cannot carry the SVG sketch: fall back to a readable label.
                return string.IsNullOrWhiteSpace(row.ShapeCode)
                    ? string.Empty
                    : "Shape " + row.ShapeCode!.Trim();

            case RebarScheduleColumnKey.BarDiameter:
                return row.BarDiameterMm.ToString("0.#", CultureInfo.InvariantCulture);

            case RebarScheduleColumnKey.Quantity:
                return row.Quantity.ToString(CultureInfo.InvariantCulture);

            case RebarScheduleColumnKey.DimA:
                return FormatMillimetre(row.DimAMm);

            case RebarScheduleColumnKey.DimB:
                return FormatMillimetre(row.DimBMm);

            case RebarScheduleColumnKey.DimC:
                return FormatMillimetre(row.DimCMm);

            case RebarScheduleColumnKey.DimD:
                return FormatMillimetre(row.DimDMm);

            case RebarScheduleColumnKey.DimE:
                return FormatMillimetre(row.DimEMm);

            case RebarScheduleColumnKey.BarLengthMm:
                return FormatMillimetre(row.BarLengthMm);

            case RebarScheduleColumnKey.TotalLengthM:
                return row.TotalLengthM.ToString("0.00", CultureInfo.InvariantCulture);

            case RebarScheduleColumnKey.UnitWeightKgPerM:
                return row.UnitWeightKgPerM.ToString("0.000", CultureInfo.InvariantCulture);

            case RebarScheduleColumnKey.TotalWeightKg:
                return row.TotalWeightKg.ToString("0.00", CultureInfo.InvariantCulture);

            case RebarScheduleColumnKey.Comments:
                return row.Comments?.Trim() ?? string.Empty;

            case RebarScheduleColumnKey.BarType:
                return row.BarType?.Trim() ?? string.Empty;

            case RebarScheduleColumnKey.SpacingMm:
                return FormatMillimetre(row.SpacingMm);

            case RebarScheduleColumnKey.DimF:
                return FormatMillimetre(row.DimFMm);

            default:
                return string.Empty;
        }
    }

    private static string FormatMillimetre(double? value)
    {
        return value.HasValue && double.IsFinite(value.Value)
            ? value.Value.ToString("0", CultureInfo.InvariantCulture)
            : string.Empty;
    }

    /// <summary>
    /// Numeric rendering of a cell for Excel. Returns <c>false</c> for text columns.
    /// </summary>
    private static bool TryGetNumber(
        RebarScheduleColumnKey key,
        RebarScheduleRow row,
        out double value,
        out int styleIndex)
    {
        switch (key)
        {
            case RebarScheduleColumnKey.RowNumber:
                value = row.RowNumber;
                styleIndex = StyleInteger;
                return true;

            case RebarScheduleColumnKey.BarDiameter:
                value = row.BarDiameterMm;
                styleIndex = StyleTrimmedDecimal;
                return true;

            case RebarScheduleColumnKey.Quantity:
                value = row.Quantity;
                styleIndex = StyleInteger;
                return true;

            case RebarScheduleColumnKey.DimA:
                return TryNullableNumber(row.DimAMm, StyleInteger, out value, out styleIndex);

            case RebarScheduleColumnKey.DimB:
                return TryNullableNumber(row.DimBMm, StyleInteger, out value, out styleIndex);

            case RebarScheduleColumnKey.DimC:
                return TryNullableNumber(row.DimCMm, StyleInteger, out value, out styleIndex);

            case RebarScheduleColumnKey.DimD:
                return TryNullableNumber(row.DimDMm, StyleInteger, out value, out styleIndex);

            case RebarScheduleColumnKey.DimE:
                return TryNullableNumber(row.DimEMm, StyleInteger, out value, out styleIndex);

            case RebarScheduleColumnKey.BarLengthMm:
                return TryNullableNumber(row.BarLengthMm, StyleInteger, out value, out styleIndex);

            case RebarScheduleColumnKey.TotalLengthM:
                value = row.TotalLengthM;
                styleIndex = StyleTwoDecimals;
                return true;

            case RebarScheduleColumnKey.UnitWeightKgPerM:
                value = row.UnitWeightKgPerM;
                styleIndex = StyleThreeDecimals;
                return true;

            case RebarScheduleColumnKey.TotalWeightKg:
                value = row.TotalWeightKg;
                styleIndex = StyleTwoDecimals;
                return true;

            case RebarScheduleColumnKey.SpacingMm:
                return TryNullableNumber(row.SpacingMm, StyleInteger, out value, out styleIndex);

            case RebarScheduleColumnKey.DimF:
                return TryNullableNumber(row.DimFMm, StyleInteger, out value, out styleIndex);

            default:
                value = 0d;
                styleIndex = StyleNormal;
                return false;
        }
    }

    private static bool TryNullableNumber(
        double? candidate,
        int style,
        out double value,
        out int styleIndex)
    {
        styleIndex = style;
        if (candidate.HasValue && double.IsFinite(candidate.Value))
        {
            value = candidate.Value;
            return true;
        }

        value = 0d;
        return false;
    }

    // ---------------------------------------------------------------------
    // Weight summary
    // ---------------------------------------------------------------------

    private readonly record struct SummaryLine(
        double Diameter,
        int BarCount,
        double TotalLengthM,
        double TotalWeightKg);

    private static IReadOnlyList<SummaryLine> BuildSummary(IReadOnlyList<RebarScheduleRow> rows)
    {
        var lines = new List<SummaryLine>();
        if (rows.Count == 0)
        {
            return lines;
        }

        foreach (DiameterWeightSummary item in RebarScheduleCalculator.SummarizeByDiameter(rows))
        {
            lines.Add(new SummaryLine(
                item.DiameterMm,
                item.TotalBars,
                item.TotalLengthM,
                item.TotalWeightKg));
        }

        return lines;
    }

    private static (int Bars, double LengthM, double WeightKg) SumSummary(IReadOnlyList<SummaryLine> summary)
    {
        int bars = 0;
        double length = 0d;
        double weight = 0d;

        foreach (SummaryLine line in summary)
        {
            bars += line.BarCount;
            length += line.TotalLengthM;
            weight += line.TotalWeightKg;
        }

        return (bars, length, weight);
    }

    private static string ResolveTitle(RebarScheduleOptions options)
    {
        string? name = options.ScheduleName;
        return string.IsNullOrWhiteSpace(name) ? DefaultTitle : name.Trim();
    }

    // ---------------------------------------------------------------------
    // CSV
    // ---------------------------------------------------------------------

    private static void ExportCsv(
        string path,
        IReadOnlyList<RebarScheduleRow> rows,
        IReadOnlyList<ColumnSpec> columns,
        RebarScheduleOptions options)
    {
        var builder = new StringBuilder();

        AppendCsvRow(builder, columns.Select(column => column.Header));

        foreach (RebarScheduleRow row in rows)
        {
            AppendCsvRow(builder, columns.Select(column => FormatText(column.Key, row)));
        }

        IReadOnlyList<SummaryLine> summary = BuildSummary(rows);

        builder.Append("\r\n");
        AppendCsvRow(builder, new[] { "Ringkasan Berat per Diameter" });
        AppendCsvRow(builder, new[] { "Diameter (mm)", "Jumlah Batang", "Total Panjang (m)", "Total Berat (kg)" });

        foreach (SummaryLine line in summary)
        {
            AppendCsvRow(builder, new[]
            {
                line.Diameter.ToString("0.#", CultureInfo.InvariantCulture),
                line.BarCount.ToString(CultureInfo.InvariantCulture),
                line.TotalLengthM.ToString("0.00", CultureInfo.InvariantCulture),
                line.TotalWeightKg.ToString("0.00", CultureInfo.InvariantCulture)
            });
        }

        (int bars, double length, double weight) = SumSummary(summary);
        AppendCsvRow(builder, new[]
        {
            "Grand Total",
            bars.ToString(CultureInfo.InvariantCulture),
            length.ToString("0.00", CultureInfo.InvariantCulture),
            weight.ToString("0.00", CultureInfo.InvariantCulture)
        });

        File.WriteAllText(path, builder.ToString(), Utf8WithBom);
    }

    private static void AppendCsvRow(StringBuilder builder, IEnumerable<string> cells)
    {
        bool first = true;
        foreach (string cell in cells)
        {
            if (!first)
            {
                builder.Append(',');
            }

            builder.Append(EscapeCsv(cell));
            first = false;
        }

        builder.Append("\r\n");
    }

    /// <summary>RFC 4180 escaping: quote when the value contains ",", a quote or a line break.</summary>
    private static string EscapeCsv(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        bool mustQuote =
            value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0 ||
            value[0] == ' ' ||
            value[^1] == ' ';

        if (!mustQuote)
        {
            return value;
        }

        return string.Concat("\"", value.Replace("\"", "\"\"", StringComparison.Ordinal), "\"");
    }

    // ---------------------------------------------------------------------
    // Native OpenXML .xlsx
    // ---------------------------------------------------------------------

    private static void ExportExcelXlsx(
        string path,
        IReadOnlyList<RebarScheduleRow> rows,
        IReadOnlyList<ColumnSpec> columns,
        RebarScheduleOptions options)
    {
        string title = ResolveTitle(options);
        IReadOnlyList<SummaryLine> summary = BuildSummary(rows);

        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Create);

        WriteXmlEntry(archive, "[Content_Types].xml", BuildContentTypes());
        WriteXmlEntry(archive, "_rels/.rels", BuildPackageRelationships());
        WriteXmlEntry(archive, "xl/workbook.xml", BuildWorkbook());
        WriteXmlEntry(archive, "xl/_rels/workbook.xml.rels", BuildWorkbookRelationships());
        WriteXmlEntry(archive, "xl/styles.xml", BuildStyles());
        WriteXmlEntry(archive, "xl/worksheets/sheet1.xml", BuildScheduleSheet(rows, columns));
        WriteXmlEntry(archive, "xl/worksheets/sheet2.xml", BuildSummarySheet(summary, title));
    }

    private static void WriteXmlEntry(ZipArchive archive, string entryName, XDocument document)
    {
        ZipArchiveEntry entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
        using Stream entryStream = entry.Open();
        using var writer = new StreamWriter(entryStream, Utf8NoBom);
        document.Save(writer, SaveOptions.None);
    }

    private static XDocument BuildContentTypes() =>
        new XDocument(
            new XElement(ContentTypesNs + "Types",
                new XElement(ContentTypesNs + "Default",
                    new XAttribute("Extension", "rels"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                new XElement(ContentTypesNs + "Default",
                    new XAttribute("Extension", "xml"),
                    new XAttribute("ContentType", "application/xml")),
                new XElement(ContentTypesNs + "Override",
                    new XAttribute("PartName", "/xl/workbook.xml"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")),
                new XElement(ContentTypesNs + "Override",
                    new XAttribute("PartName", "/xl/worksheets/sheet1.xml"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml")),
                new XElement(ContentTypesNs + "Override",
                    new XAttribute("PartName", "/xl/worksheets/sheet2.xml"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml")),
                new XElement(ContentTypesNs + "Override",
                    new XAttribute("PartName", "/xl/styles.xml"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"))));

    private static XDocument BuildPackageRelationships() =>
        new XDocument(
            new XElement(PackageRelationshipsNs + "Relationships",
                new XElement(PackageRelationshipsNs + "Relationship",
                    new XAttribute("Id", "rId1"),
                    new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"),
                    new XAttribute("Target", "xl/workbook.xml"))));

    private static XDocument BuildWorkbook() =>
        new XDocument(
            new XElement(SpreadsheetNs + "workbook",
                new XAttribute(XNamespace.Xmlns + "r", RelationshipsNs.NamespaceName),
                new XElement(SpreadsheetNs + "sheets",
                    new XElement(SpreadsheetNs + "sheet",
                        new XAttribute("name", "Rebar Schedule"),
                        new XAttribute("sheetId", "1"),
                        new XAttribute(RelationshipsNs + "id", "rId1")),
                    new XElement(SpreadsheetNs + "sheet",
                        new XAttribute("name", "Ringkasan Berat"),
                        new XAttribute("sheetId", "2"),
                        new XAttribute(RelationshipsNs + "id", "rId2")))));

    private static XDocument BuildWorkbookRelationships() =>
        new XDocument(
            new XElement(PackageRelationshipsNs + "Relationships",
                new XElement(PackageRelationshipsNs + "Relationship",
                    new XAttribute("Id", "rId1"),
                    new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"),
                    new XAttribute("Target", "worksheets/sheet1.xml")),
                new XElement(PackageRelationshipsNs + "Relationship",
                    new XAttribute("Id", "rId2"),
                    new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"),
                    new XAttribute("Target", "worksheets/sheet2.xml")),
                new XElement(PackageRelationshipsNs + "Relationship",
                    new XAttribute("Id", "rId3"),
                    new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles"),
                    new XAttribute("Target", "styles.xml"))));

    private static XDocument BuildStyles()
    {
        XElement Border(string? color) =>
            string.IsNullOrEmpty(color)
                ? new XElement(SpreadsheetNs + "border",
                    new XElement(SpreadsheetNs + "left"),
                    new XElement(SpreadsheetNs + "right"),
                    new XElement(SpreadsheetNs + "top"),
                    new XElement(SpreadsheetNs + "bottom"),
                    new XElement(SpreadsheetNs + "diagonal"))
                : new XElement(SpreadsheetNs + "border",
                    new XElement(SpreadsheetNs + "left", new XAttribute("style", "thin"), ColorElement(color)),
                    new XElement(SpreadsheetNs + "right", new XAttribute("style", "thin"), ColorElement(color)),
                    new XElement(SpreadsheetNs + "top", new XAttribute("style", "thin"), ColorElement(color)),
                    new XElement(SpreadsheetNs + "bottom", new XAttribute("style", "thin"), ColorElement(color)),
                    new XElement(SpreadsheetNs + "diagonal"));

        XElement Xf(int numFmtId, int fontId, int fillId, int borderId, bool applyNumber, bool center, bool wrap)
        {
            var xf = new XElement(SpreadsheetNs + "xf",
                new XAttribute("numFmtId", numFmtId),
                new XAttribute("fontId", fontId),
                new XAttribute("fillId", fillId),
                new XAttribute("borderId", borderId),
                new XAttribute("xfId", "0"));

            if (applyNumber)
            {
                xf.Add(new XAttribute("applyNumberFormat", "1"));
            }

            if (fontId != 0)
            {
                xf.Add(new XAttribute("applyFont", "1"));
            }

            if (fillId != 0)
            {
                xf.Add(new XAttribute("applyFill", "1"));
            }

            if (borderId != 0)
            {
                xf.Add(new XAttribute("applyBorder", "1"));
            }

            if (center || wrap)
            {
                var alignment = new XElement(SpreadsheetNs + "alignment",
                    new XAttribute("vertical", "center"));
                if (center)
                {
                    alignment.Add(new XAttribute("horizontal", "center"));
                }

                if (wrap)
                {
                    alignment.Add(new XAttribute("wrapText", "1"));
                }

                xf.Add(new XAttribute("applyAlignment", "1"));
                xf.Add(alignment);
            }

            return xf;
        }

        return new XDocument(
            new XElement(SpreadsheetNs + "styleSheet",
                new XElement(SpreadsheetNs + "numFmts",
                    new XAttribute("count", "4"),
                    NumFmt(164, "0.00"),
                    NumFmt(165, "0"),
                    NumFmt(166, "0.000"),
                    NumFmt(167, "0.#")),
                new XElement(SpreadsheetNs + "fonts",
                    new XAttribute("count", "4"),
                    new XElement(SpreadsheetNs + "font",
                        new XElement(SpreadsheetNs + "sz", new XAttribute("val", "10")),
                        new XElement(SpreadsheetNs + "name", new XAttribute("val", "Calibri"))),
                    new XElement(SpreadsheetNs + "font",
                        new XElement(SpreadsheetNs + "b"),
                        new XElement(SpreadsheetNs + "sz", new XAttribute("val", "10")),
                        new XElement(SpreadsheetNs + "color", new XAttribute("rgb", "FFFFFFFF")),
                        new XElement(SpreadsheetNs + "name", new XAttribute("val", "Calibri"))),
                    new XElement(SpreadsheetNs + "font",
                        new XElement(SpreadsheetNs + "b"),
                        new XElement(SpreadsheetNs + "sz", new XAttribute("val", "10")),
                        new XElement(SpreadsheetNs + "name", new XAttribute("val", "Calibri"))),
                    new XElement(SpreadsheetNs + "font",
                        new XElement(SpreadsheetNs + "b"),
                        new XElement(SpreadsheetNs + "sz", new XAttribute("val", "13")),
                        new XElement(SpreadsheetNs + "color", new XAttribute("rgb", "FF0F3F66")),
                        new XElement(SpreadsheetNs + "name", new XAttribute("val", "Calibri")))),
                new XElement(SpreadsheetNs + "fills",
                    new XAttribute("count", "4"),
                    new XElement(SpreadsheetNs + "fill",
                        new XElement(SpreadsheetNs + "patternFill", new XAttribute("patternType", "none"))),
                    new XElement(SpreadsheetNs + "fill",
                        new XElement(SpreadsheetNs + "patternFill", new XAttribute("patternType", "gray125"))),
                    new XElement(SpreadsheetNs + "fill",
                        new XElement(SpreadsheetNs + "patternFill",
                            new XAttribute("patternType", "solid"),
                            new XElement(SpreadsheetNs + "fgColor", new XAttribute("rgb", "FF11629F")),
                            new XElement(SpreadsheetNs + "bgColor", new XAttribute("indexed", "64")))),
                    new XElement(SpreadsheetNs + "fill",
                        new XElement(SpreadsheetNs + "patternFill",
                            new XAttribute("patternType", "solid"),
                            new XElement(SpreadsheetNs + "fgColor", new XAttribute("rgb", "FFEAF2FA")),
                            new XElement(SpreadsheetNs + "bgColor", new XAttribute("indexed", "64"))))),
                new XElement(SpreadsheetNs + "borders",
                    new XAttribute("count", "2"),
                    Border(null),
                    Border("FFD3DFEA")),
                new XElement(SpreadsheetNs + "cellStyleXfs",
                    new XAttribute("count", "1"),
                    new XElement(SpreadsheetNs + "xf",
                        new XAttribute("numFmtId", "0"),
                        new XAttribute("fontId", "0"),
                        new XAttribute("fillId", "0"),
                        new XAttribute("borderId", "0"))),
                new XElement(SpreadsheetNs + "cellXfs",
                    new XAttribute("count", "10"),
                    Xf(0, 0, 0, 1, false, false, false),            // 0 normal
                    Xf(0, 1, 2, 1, false, true, true),              // 1 header
                    Xf(0, 2, 3, 1, false, false, false),            // 2 total row
                    Xf(165, 0, 0, 1, true, false, false),           // 3 integer
                    Xf(164, 0, 0, 1, true, false, false),           // 4 0.00
                    Xf(166, 0, 0, 1, true, false, false),           // 5 0.000
                    Xf(167, 0, 0, 1, true, false, false),           // 6 0.#
                    Xf(164, 2, 3, 1, true, false, false),           // 7 total 0.00
                    Xf(165, 2, 3, 1, true, false, false),           // 8 total integer
                    Xf(0, 3, 0, 0, false, false, false)),           // 9 title
                new XElement(SpreadsheetNs + "cellStyles",
                    new XAttribute("count", "1"),
                    new XElement(SpreadsheetNs + "cellStyle",
                        new XAttribute("name", "Normal"),
                        new XAttribute("xfId", "0"),
                        new XAttribute("builtinId", "0")))));
    }

    private static XElement NumFmt(int id, string formatCode) =>
        new(SpreadsheetNs + "numFmt",
            new XAttribute("numFmtId", id.ToString(CultureInfo.InvariantCulture)),
            new XAttribute("formatCode", formatCode));

    private static XElement ColorElement(string rgb) =>
        new(SpreadsheetNs + "color", new XAttribute("rgb", rgb));

    private static XDocument BuildScheduleSheet(
        IReadOnlyList<RebarScheduleRow> rows,
        IReadOnlyList<ColumnSpec> columns)
    {
        var sheetData = new XElement(SpreadsheetNs + "sheetData");

        // Header row (frozen).
        var header = new XElement(SpreadsheetNs + "row",
            new XAttribute("r", "1"),
            new XAttribute("ht", "30"),
            new XAttribute("customHeight", "1"));

        for (int i = 0; i < columns.Count; i++)
        {
            header.Add(BuildTextCell(CellReference(i + 1, 1), columns[i].Header, StyleHeader));
        }

        sheetData.Add(header);

        int rowIndex = 1;
        foreach (RebarScheduleRow row in rows)
        {
            rowIndex++;
            var xRow = new XElement(SpreadsheetNs + "row",
                new XAttribute("r", rowIndex.ToString(CultureInfo.InvariantCulture)));

            for (int i = 0; i < columns.Count; i++)
            {
                RebarScheduleColumnKey key = columns[i].Key;
                string reference = CellReference(i + 1, rowIndex);

                if (TryGetNumber(key, row, out double number, out int style) && double.IsFinite(number))
                {
                    xRow.Add(BuildNumberCell(reference, number, style));
                }
                else
                {
                    xRow.Add(BuildTextCell(reference, FormatText(key, row), StyleNormal));
                }
            }

            sheetData.Add(xRow);
        }

        // Bold TOTAL row.
        rowIndex++;
        var totalRow = new XElement(SpreadsheetNs + "row",
            new XAttribute("r", rowIndex.ToString(CultureInfo.InvariantCulture)),
            new XAttribute("ht", "20"),
            new XAttribute("customHeight", "1"));

        for (int i = 0; i < columns.Count; i++)
        {
            string reference = CellReference(i + 1, rowIndex);

            if (i == 0)
            {
                totalRow.Add(BuildTextCell(reference, "TOTAL", StyleTotal));
                continue;
            }

            double? total = ColumnTotal(columns[i].Key, rows);
            if (total.HasValue && double.IsFinite(total.Value))
            {
                int style = columns[i].Key == RebarScheduleColumnKey.Quantity
                    ? StyleTotalInteger
                    : StyleTotalTwoDecimals;
                totalRow.Add(BuildNumberCell(reference, total.Value, style));
            }
            else
            {
                totalRow.Add(BuildTextCell(reference, string.Empty, StyleTotal));
            }
        }

        sheetData.Add(totalRow);

        var cols = new XElement(SpreadsheetNs + "cols");
        for (int i = 0; i < columns.Count; i++)
        {
            cols.Add(new XElement(SpreadsheetNs + "col",
                new XAttribute("min", (i + 1).ToString(CultureInfo.InvariantCulture)),
                new XAttribute("max", (i + 1).ToString(CultureInfo.InvariantCulture)),
                new XAttribute("width", ResolveExcelColumnWidth(columns[i]).ToString("0.##", CultureInfo.InvariantCulture)),
                new XAttribute("customWidth", "1")));
        }

        return new XDocument(
            new XElement(SpreadsheetNs + "worksheet",
                new XElement(SpreadsheetNs + "sheetViews",
                    new XElement(SpreadsheetNs + "sheetView",
                        new XAttribute("workbookViewId", "0"),
                        new XElement(SpreadsheetNs + "pane",
                            new XAttribute("ySplit", "1"),
                            new XAttribute("topLeftCell", "A2"),
                            new XAttribute("activePane", "bottomLeft"),
                            new XAttribute("state", "frozen")),
                        new XElement(SpreadsheetNs + "selection",
                            new XAttribute("pane", "bottomLeft"),
                            new XAttribute("activeCell", "A2"),
                            new XAttribute("sqref", "A2")))),
                cols,
                sheetData));
    }

    private static XDocument BuildSummarySheet(
        IReadOnlyList<SummaryLine> summary,
        string title)
    {
        var sheetData = new XElement(SpreadsheetNs + "sheetData");

        // Title row, merged across the four summary columns.
        sheetData.Add(new XElement(SpreadsheetNs + "row",
            new XAttribute("r", "1"),
            new XAttribute("ht", "24"),
            new XAttribute("customHeight", "1"),
            BuildTextCell("A1", title + " \u2014 Ringkasan Berat per Diameter", StyleTitle)));

        // Column headers.
        var header = new XElement(SpreadsheetNs + "row",
            new XAttribute("r", "2"),
            new XAttribute("ht", "28"),
            new XAttribute("customHeight", "1"));

        header.Add(BuildTextCell("A2", "Diameter (mm)", StyleHeader));
        header.Add(BuildTextCell("B2", "Jumlah Batang", StyleHeader));
        header.Add(BuildTextCell("C2", "Total Panjang (m)", StyleHeader));
        header.Add(BuildTextCell("D2", "Total Berat (kg)", StyleHeader));
        sheetData.Add(header);

        int rowIndex = 2;
        foreach (SummaryLine line in summary)
        {
            rowIndex++;
            sheetData.Add(new XElement(SpreadsheetNs + "row",
                new XAttribute("r", rowIndex.ToString(CultureInfo.InvariantCulture)),
                BuildNumberCell(CellReference(1, rowIndex), line.Diameter, StyleTrimmedDecimal),
                BuildNumberCell(CellReference(2, rowIndex), line.BarCount, StyleInteger),
                BuildNumberCell(CellReference(3, rowIndex), line.TotalLengthM, StyleTwoDecimals),
                BuildNumberCell(CellReference(4, rowIndex), line.TotalWeightKg, StyleTwoDecimals)));
        }

        (int bars, double length, double weight) = SumSummary(summary);
        rowIndex++;
        sheetData.Add(new XElement(SpreadsheetNs + "row",
            new XAttribute("r", rowIndex.ToString(CultureInfo.InvariantCulture)),
            new XAttribute("ht", "20"),
            new XAttribute("customHeight", "1"),
            BuildTextCell(CellReference(1, rowIndex), "Grand Total", StyleTotal),
            BuildNumberCell(CellReference(2, rowIndex), bars, StyleTotalInteger),
            BuildNumberCell(CellReference(3, rowIndex), length, StyleTotalTwoDecimals),
            BuildNumberCell(CellReference(4, rowIndex), weight, StyleTotalTwoDecimals)));

        var cols = new XElement(SpreadsheetNs + "cols",
            new XElement(SpreadsheetNs + "col",
                new XAttribute("min", "1"), new XAttribute("max", "1"),
                new XAttribute("width", "16"), new XAttribute("customWidth", "1")),
            new XElement(SpreadsheetNs + "col",
                new XAttribute("min", "2"), new XAttribute("max", "2"),
                new XAttribute("width", "16"), new XAttribute("customWidth", "1")),
            new XElement(SpreadsheetNs + "col",
                new XAttribute("min", "3"), new XAttribute("max", "3"),
                new XAttribute("width", "18"), new XAttribute("customWidth", "1")),
            new XElement(SpreadsheetNs + "col",
                new XAttribute("min", "4"), new XAttribute("max", "4"),
                new XAttribute("width", "18"), new XAttribute("customWidth", "1")));

        return new XDocument(
            new XElement(SpreadsheetNs + "worksheet",
                new XElement(SpreadsheetNs + "sheetViews",
                    new XElement(SpreadsheetNs + "sheetView",
                        new XAttribute("workbookViewId", "0"))),
                cols,
                sheetData,
                new XElement(SpreadsheetNs + "mergeCells",
                    new XAttribute("count", "1"),
                    new XElement(SpreadsheetNs + "mergeCell", new XAttribute("ref", "A1:D1")))));
    }

    private static XElement BuildTextCell(string reference, string? text, int style) =>
        new(SpreadsheetNs + "c",
            new XAttribute("r", reference),
            new XAttribute("s", style.ToString(CultureInfo.InvariantCulture)),
            new XAttribute("t", "inlineStr"),
            new XElement(SpreadsheetNs + "is",
                new XElement(SpreadsheetNs + "t",
                    new XAttribute(XNamespace.Xml + "space", "preserve"),
                    text ?? string.Empty)));

    private static XElement BuildNumberCell(string reference, double value, int style) =>
        new(SpreadsheetNs + "c",
            new XAttribute("r", reference),
            new XAttribute("s", style.ToString(CultureInfo.InvariantCulture)),
            new XElement(SpreadsheetNs + "v",
                value.ToString("0.############", CultureInfo.InvariantCulture)));

    private static double? ColumnTotal(RebarScheduleColumnKey key, IReadOnlyList<RebarScheduleRow> rows)
    {
        switch (key)
        {
            case RebarScheduleColumnKey.Quantity:
                return rows.Sum(row => (double)row.Quantity);

            case RebarScheduleColumnKey.BarLengthMm:
                return rows.Sum(row => (double?)row.BarLengthMm ?? 0d);

            case RebarScheduleColumnKey.TotalLengthM:
                return rows.Sum(row => row.TotalLengthM);

            case RebarScheduleColumnKey.TotalWeightKg:
                return rows.Sum(row => row.TotalWeightKg);

            default:
                return null;
        }
    }

    /// <summary>
    /// Excel column width for a scheduled column. A configured paper width scales
    /// proportionally; fields without a width fall back to the tuned per-key defaults.
    /// </summary>
    private static double ResolveExcelColumnWidth(ColumnSpec column)
    {
        if (column.WidthMm > 0.0 && double.IsFinite(column.WidthMm))
        {
            return Math.Clamp(column.WidthMm * 0.55, 8.0, 50.0);
        }

        return GetColumnWidth(column.Key);
    }

    private static double GetColumnWidth(RebarScheduleColumnKey key) => key switch
    {
        RebarScheduleColumnKey.RowNumber => 5.5,
        RebarScheduleColumnKey.HostMark => 12,
        RebarScheduleColumnKey.Partition => 14,
        RebarScheduleColumnKey.RebarNumber => 11,
        RebarScheduleColumnKey.ShapeCode => 11,
        RebarScheduleColumnKey.BendingDetailNative => 16,
        RebarScheduleColumnKey.BarDiameter => 10,
        RebarScheduleColumnKey.Quantity => 9,
        RebarScheduleColumnKey.DimA => 9,
        RebarScheduleColumnKey.DimB => 9,
        RebarScheduleColumnKey.DimC => 9,
        RebarScheduleColumnKey.DimD => 9,
        RebarScheduleColumnKey.DimE => 9,
        RebarScheduleColumnKey.BarLengthMm => 17,
        RebarScheduleColumnKey.TotalLengthM => 15,
        RebarScheduleColumnKey.UnitWeightKgPerM => 13,
        RebarScheduleColumnKey.TotalWeightKg => 14,
        RebarScheduleColumnKey.Comments => 24,
        RebarScheduleColumnKey.BarType => 14,
        RebarScheduleColumnKey.SpacingMm => 10,
        RebarScheduleColumnKey.DimF => 9,
        _ => 12
    };

    /// <summary>1-based column index to Excel column letters (1 = A, 27 = AA).</summary>
    private static string GetColumnName(int columnIndex)
    {
        if (columnIndex < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(columnIndex));
        }

        var builder = new StringBuilder(3);
        int index = columnIndex;

        while (index > 0)
        {
            int remainder = (index - 1) % 26;
            builder.Insert(0, (char)('A' + remainder));
            index = (index - 1) / 26;
        }

        return builder.ToString();
    }

    private static string CellReference(int columnIndex, int rowIndex) =>
        GetColumnName(columnIndex) + rowIndex.ToString(CultureInfo.InvariantCulture);

    // ---------------------------------------------------------------------
    // Printable HTML
    // ---------------------------------------------------------------------

    private static void ExportHtml(
        string path,
        IReadOnlyList<RebarScheduleRow> rows,
        IReadOnlyList<ColumnSpec> columns,
        RebarScheduleOptions options)
    {
        string title = ResolveTitle(options);
        IReadOnlyList<SummaryLine> summary = BuildSummary(rows);
        (int bars, double length, double weight) = SumSummary(summary);

        var builder = new StringBuilder(8192);

        builder.AppendLine("<!DOCTYPE html>");
        builder.AppendLine("<html lang=\"id\">");
        builder.AppendLine("<head>");
        builder.AppendLine("<meta charset=\"utf-8\" />");
        builder.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\" />");
        builder.Append("<title>").Append(HtmlEncode(title)).AppendLine("</title>");
        builder.AppendLine("<style>");
        builder.AppendLine(HtmlStyles);
        builder.AppendLine("</style>");
        builder.AppendLine("</head>");
        builder.AppendLine("<body>");

        builder.AppendLine("<header class=\"doc-head\">");
        builder.AppendLine("<div class=\"doc-title\">");
        builder.Append("<h1>").Append(HtmlEncode(title)).AppendLine("</h1>");
        builder.AppendLine("<p class=\"sub\">Bar Bending Schedule &mdash; Ringkasan Pembesian</p>");
        builder.AppendLine("</div>");
        builder.AppendLine("<div class=\"meta\">");
        builder.Append("<span>Dicetak: ")
            .Append(DateTime.Now.ToString("dd MMM yyyy HH:mm", CultureInfo.InvariantCulture))
            .AppendLine("</span>");
        builder.Append("<span>")
            .Append(rows.Count.ToString(CultureInfo.InvariantCulture))
            .AppendLine(" baris jadwal</span>");
        builder.AppendLine("</div>");
        builder.AppendLine("</header>");

        builder.AppendLine("<table class=\"bbs\">");
        builder.AppendLine("<thead>");
        builder.AppendLine("<tr>");
        foreach (ColumnSpec column in columns)
        {
            builder.Append("<th style=\"")
                .Append(BuildHtmlCellStyle(column))
                .Append("\">")
                .Append(HtmlEncode(column.Header))
                .AppendLine("</th>");
        }

        builder.AppendLine("</tr>");
        builder.AppendLine("</thead>");
        builder.AppendLine("<tbody>");

        foreach (RebarScheduleRow row in rows)
        {
            builder.AppendLine("<tr>");
            foreach (ColumnSpec column in columns)
            {
                builder.AppendLine(BuildHtmlCell(column, row));
            }

            builder.AppendLine("</tr>");
        }

        builder.AppendLine("</tbody>");
        builder.AppendLine("</table>");

        builder.AppendLine("<section class=\"summary\">");
        builder.AppendLine("<h2>Ringkasan Berat per Diameter</h2>");
        builder.AppendLine("<table class=\"summary-table\">");
        builder.AppendLine("<thead>");
        builder.AppendLine("<tr>");
        builder.AppendLine("<th>Diameter (mm)</th>");
        builder.AppendLine("<th>Jumlah Batang</th>");
        builder.AppendLine("<th>Total Panjang (m)</th>");
        builder.AppendLine("<th>Total Berat (kg)</th>");
        builder.AppendLine("</tr>");
        builder.AppendLine("</thead>");
        builder.AppendLine("<tbody>");

        foreach (SummaryLine line in summary)
        {
            builder.AppendLine("<tr>");
            builder.Append("<td class=\"num\">")
                .Append(line.Diameter.ToString("0.#", CultureInfo.InvariantCulture))
                .AppendLine("</td>");
            builder.Append("<td class=\"num\">")
                .Append(line.BarCount.ToString(CultureInfo.InvariantCulture))
                .AppendLine("</td>");
            builder.Append("<td class=\"num\">")
                .Append(line.TotalLengthM.ToString("0.00", CultureInfo.InvariantCulture))
                .AppendLine("</td>");
            builder.Append("<td class=\"num\">")
                .Append(line.TotalWeightKg.ToString("0.00", CultureInfo.InvariantCulture))
                .AppendLine("</td>");
            builder.AppendLine("</tr>");
        }

        builder.AppendLine("</tbody>");
        builder.AppendLine("<tfoot>");
        builder.AppendLine("<tr>");
        builder.AppendLine("<td>Grand Total</td>");
        builder.Append("<td class=\"num\">").Append(bars.ToString(CultureInfo.InvariantCulture)).AppendLine("</td>");
        builder.Append("<td class=\"num\">").Append(length.ToString("0.00", CultureInfo.InvariantCulture)).AppendLine("</td>");
        builder.Append("<td class=\"num\">").Append(weight.ToString("0.00", CultureInfo.InvariantCulture)).AppendLine("</td>");
        builder.AppendLine("</tr>");
        builder.AppendLine("</tfoot>");
        builder.AppendLine("</table>");
        builder.AppendLine("</section>");

        builder.AppendLine("<footer>");
        builder.Append("<span>HBR 2 Rebar: dokumen dihasilkan otomatis</span>");
        builder.Append("<span>Total berat pembesian: ")
            .Append(weight.ToString("0.00", CultureInfo.InvariantCulture))
            .AppendLine(" kg</span>");
        builder.AppendLine("</footer>");

        builder.AppendLine("</body>");
        builder.AppendLine("</html>");

        File.WriteAllText(path, builder.ToString(), Utf8NoBom);
    }

    /// <summary>
    /// Inline style for a schedule cell: the configured alignment plus a subtle
    /// minimum width derived from the paper-space column width.
    /// </summary>
    private static string BuildHtmlCellStyle(ColumnSpec column)
    {
        var builder = new StringBuilder(48);
        builder.Append("text-align:").Append(GetCssAlignment(column.Alignment));

        if (column.WidthMm > 0.0 && double.IsFinite(column.WidthMm))
        {
            builder.Append(";min-width:")
                .Append(column.WidthMm.ToString("0.#", CultureInfo.InvariantCulture))
                .Append("mm");
        }

        builder.Append(';');
        return builder.ToString();
    }

    private static string GetCssAlignment(ScheduleColumnAlignment alignment) => alignment switch
    {
        ScheduleColumnAlignment.Center => "center",
        ScheduleColumnAlignment.Right => "right",
        _ => "left"
    };

    private static string BuildHtmlCell(ColumnSpec column, RebarScheduleRow row)
    {
        string style = BuildHtmlCellStyle(column);

        if (column.Key == RebarScheduleColumnKey.BendingDetailNative)
        {
            return "<td class=\"shape-cell\" style=\"" + style + "\">" + BuildShapeSvg(row) + "</td>";
        }

        string text = FormatText(column.Key, row);
        string cssClass = GetHtmlCellClass(column.Key);

        var builder = new StringBuilder(96);
        builder.Append("<td");
        if (cssClass.Length > 0)
        {
            builder.Append(" class=\"").Append(cssClass).Append('"');
        }

        builder.Append(" style=\"").Append(style).Append("\">")
            .Append(HtmlEncode(text)).Append("</td>");
        return builder.ToString();
    }

    private static string GetHtmlCellClass(RebarScheduleColumnKey key) => key switch
    {
        RebarScheduleColumnKey.RowNumber => "ctr",
        RebarScheduleColumnKey.BendingDetailNative => "shape-cell",
        RebarScheduleColumnKey.BarDiameter => "num",
        RebarScheduleColumnKey.Quantity => "num",
        RebarScheduleColumnKey.DimA => "num",
        RebarScheduleColumnKey.DimB => "num",
        RebarScheduleColumnKey.DimC => "num",
        RebarScheduleColumnKey.DimD => "num",
        RebarScheduleColumnKey.DimE => "num",
        RebarScheduleColumnKey.BarLengthMm => "num",
        RebarScheduleColumnKey.TotalLengthM => "num",
        RebarScheduleColumnKey.UnitWeightKgPerM => "num",
        RebarScheduleColumnKey.TotalWeightKg => "num",
        RebarScheduleColumnKey.SpacingMm => "num",
        RebarScheduleColumnKey.DimF => "num",
        _ => string.Empty
    };

    /// <summary>
    /// Renders the bar shape as an inline SVG sketch fitted into a 100 x 44 view box.
    /// Falls back to the shape code when no points are available.
    /// </summary>
    private static string BuildShapeSvg(RebarScheduleRow row)
    {
        string code = row.ShapeCode?.Trim() ?? string.Empty;
        IReadOnlyList<ShapePoint2D>? points = row.ShapePoints2D;

        if (points is null || points.Count == 0)
        {
            return HtmlEncode(code.Length > 0 ? code : "-");
        }

        const double boxWidth = 100d;
        const double boxHeight = 44d;
        const double padding = 5d;

        double minX = double.MaxValue;
        double minY = double.MaxValue;
        double maxX = double.MinValue;
        double maxY = double.MinValue;

        foreach (ShapePoint2D point in points)
        {
            minX = Math.Min(minX, point.X);
            maxX = Math.Max(maxX, point.X);
            minY = Math.Min(minY, point.Y);
            maxY = Math.Max(maxY, point.Y);
        }

        double width = maxX - minX;
        double height = maxY - minY;

        double scale = Math.Min(
            width > 0 ? (boxWidth - (2 * padding)) / width : double.MaxValue,
            height > 0 ? (boxHeight - (2 * padding)) / height : double.MaxValue);

        if (!double.IsFinite(scale) || scale <= 0)
        {
            scale = 1d;
        }

        double offsetX = (boxWidth - (width * scale)) / 2d;
        double offsetY = (boxHeight - (height * scale)) / 2d;

        var coordinates = new StringBuilder(points.Count * 14);
        double firstX = 0d;
        double firstY = 0d;
        bool first = true;

        foreach (ShapePoint2D point in points)
        {
            double x = offsetX + ((point.X - minX) * scale);
            // SVG y grows downwards; flip so that model +Y points up.
            double y = boxHeight - (offsetY + ((point.Y - minY) * scale));

            if (first)
            {
                firstX = x;
                firstY = y;
                first = false;
            }
            else
            {
                coordinates.Append(' ');
            }

            coordinates
                .Append(x.ToString("0.##", CultureInfo.InvariantCulture))
                .Append(',')
                .Append(y.ToString("0.##", CultureInfo.InvariantCulture));
        }

        string label = code.Length > 0 ? code : "besi";

        var builder = new StringBuilder(256);
        builder.Append("<svg class=\"shape\" viewBox=\"0 0 100 44\" role=\"img\" aria-label=\"Bentuk ")
            .Append(HtmlEncode(label))
            .Append("\" xmlns=\"http://www.w3.org/2000/svg\">");

        if (points.Count == 1)
        {
            builder.Append("<circle cx=\"")
                .Append(firstX.ToString("0.##", CultureInfo.InvariantCulture))
                .Append("\" cy=\"")
                .Append(firstY.ToString("0.##", CultureInfo.InvariantCulture))
                .Append("\" r=\"2.5\" fill=\"#11629F\" />");
        }
        else
        {
            builder.Append("<polyline fill=\"none\" stroke=\"#11629F\" stroke-width=\"2\" stroke-linecap=\"round\" stroke-linejoin=\"round\" points=\"")
                .Append(coordinates)
                .Append("\" />");
        }

        builder.Append("</svg>");
        return builder.ToString();
    }

    private static string HtmlEncode(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);

    private const string HtmlStyles = """
        @page { size: A4 landscape; margin: 12mm; }

        * { box-sizing: border-box; }

        html, body {
            margin: 0;
            padding: 0;
            background: #ffffff;
            color: #1f2933;
        }

        body {
            font-family: "Segoe UI", "Helvetica Neue", Arial, sans-serif;
            font-size: 10.5pt;
            line-height: 1.35;
            -webkit-print-color-adjust: exact;
            print-color-adjust: exact;
        }

        .doc-head {
            display: flex;
            justify-content: space-between;
            align-items: flex-end;
            gap: 16px;
            border-bottom: 3px solid #11629F;
            padding-bottom: 8px;
            margin-bottom: 14px;
        }

        .doc-head h1 {
            margin: 0 0 3px;
            font-size: 17pt;
            font-weight: 700;
            color: #0f3f66;
            letter-spacing: 0.01em;
        }

        .sub {
            margin: 0;
            font-size: 9pt;
            color: #5b6b7b;
            text-transform: uppercase;
            letter-spacing: 0.08em;
        }

        .meta {
            text-align: right;
            font-size: 8.5pt;
            color: #5b6b7b;
            line-height: 1.5;
            white-space: nowrap;
        }

        .meta span { display: block; }

        table {
            border-collapse: collapse;
            width: 100%;
        }

        thead { display: table-header-group; }

        tr { page-break-inside: avoid; }

        .bbs thead th {
            background: #11629F;
            color: #ffffff;
            font-size: 8.5pt;
            font-weight: 600;
            text-align: center;
            vertical-align: middle;
            padding: 6px 5px;
            border: 1px solid #0d4d7d;
        }

        .bbs tbody td {
            border: 1px solid #d3dfea;
            padding: 4px 5px;
            font-size: 8.5pt;
            vertical-align: middle;
            white-space: nowrap;
        }

        .bbs tbody tr:nth-child(even) td { background: #f6fafd; }

        .num {
            text-align: right;
            font-variant-numeric: tabular-nums;
        }

        .ctr { text-align: center; }

        .shape-cell {
            text-align: center;
            padding: 2px 4px;
        }

        svg.shape {
            display: block;
            width: 62px;
            height: 27px;
            margin: 0 auto;
        }

        .summary {
            margin-top: 18px;
            page-break-inside: avoid;
        }

        .summary h2 {
            margin: 0 0 6px;
            font-size: 11pt;
            font-weight: 700;
            color: #0f3f66;
        }

        .summary-table {
            width: auto;
            min-width: 62%;
            max-width: 100%;
        }

        .summary-table thead th {
            background: #11629F;
            color: #ffffff;
            font-size: 8.5pt;
            font-weight: 600;
            text-align: center;
            padding: 5px 8px;
            border: 1px solid #0d4d7d;
        }

        .summary-table tbody td {
            border: 1px solid #d3dfea;
            padding: 4px 8px;
            font-size: 8.5pt;
        }

        .summary-table tbody tr:nth-child(even) td { background: #f6fafd; }

        .summary-table tfoot td {
            background: #EAF2FA;
            font-weight: 700;
            border: 1px solid #c3d6e6;
            padding: 5px 8px;
            font-size: 8.5pt;
        }

        footer {
            display: flex;
            justify-content: space-between;
            gap: 12px;
            margin-top: 14px;
            padding-top: 6px;
            border-top: 1px solid #d3dfea;
            font-size: 8pt;
            color: #7b8794;
        }
        """;
}
