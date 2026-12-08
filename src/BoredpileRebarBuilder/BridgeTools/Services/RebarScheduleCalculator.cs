using System.Globalization;
using BoredpileRebarBuilder.BridgeTools.Models;

namespace BoredpileRebarBuilder.BridgeTools.Services;

/// <summary>
/// Pure (Revit-free) helpers that turn collected rebar data into bar bending
/// schedule (BBS) rows, weights and per-diameter summaries.
/// </summary>
public static class RebarScheduleCalculator
{
    private const double DefaultSteelDensityKgPerM3 = 7850.0;

    /// <summary>
    /// Unit weight of a round bar: <c>π · (d²/4) · ρ</c>. Returns <c>0</c> for a
    /// non-positive diameter or density.
    /// </summary>
    public static double ComputeUnitWeightKgPerM(
        double diameterMm,
        double steelDensityKgPerM3 = DefaultSteelDensityKgPerM3)
    {
        if (diameterMm <= 0.0 || steelDensityKgPerM3 <= 0.0)
        {
            return 0.0;
        }

        double diameterM = diameterMm / 1000.0;
        return Math.PI * (diameterM * diameterM / 4.0) * steelDensityKgPerM3;
    }

    /// <summary>Weight of <paramref name="totalLengthM"/> metres of bar.</summary>
    public static double ComputeTotalWeightKg(
        double diameterMm,
        double totalLengthM,
        double steelDensityKgPerM3 = DefaultSteelDensityKgPerM3)
    {
        if (totalLengthM <= 0.0)
        {
            return 0.0;
        }

        return ComputeUnitWeightKgPerM(diameterMm, steelDensityKgPerM3) * totalLengthM;
    }

    /// <summary>
    /// Optionally merges rows that describe the same bar mark, recomputes weights
    /// for every row, sorts by element / bar mark and assigns 1-based row numbers.
    /// </summary>
    public static List<RebarScheduleRow> BuildRows(
        IReadOnlyList<RebarScheduleRow> rawRows,
        bool groupByHostAndBar,
        double steelDensityKgPerM3 = DefaultSteelDensityKgPerM3)
    {
        List<RebarScheduleRow> rows = BuildRowsCore(rawRows, groupByHostAndBar, steelDensityKgPerM3);

        rows.Sort(CompareRows);
        AssignRowNumbers(rows);

        return rows;
    }

    /// <summary>
    /// Options-driven build: applies <see cref="RebarScheduleOptions.Filters"/> to the
    /// raw rows, groups/recomputes weights when requested, sorts by
    /// <see cref="RebarScheduleOptions.SortRules"/> and renumbers the result.
    /// </summary>
    public static List<RebarScheduleRow> BuildRows(
        IReadOnlyList<RebarScheduleRow> rawRows,
        RebarScheduleOptions options)
    {
        if (options is null)
        {
            return BuildRows(rawRows, groupByHostAndBar: true);
        }

        List<RebarScheduleRow> filtered = ApplyFilters(rawRows, options.Filters);
        if (filtered.Count == 0)
        {
            return [];
        }

        List<RebarScheduleRow> rows = BuildRowsCore(
            filtered,
            options.GroupByHostAndBar,
            options.SteelDensityKgPerM3);

        IReadOnlyList<ScheduleSortRule>? rules = options.SortRules;
        if (rules is null || rules.Count == 0)
        {
            rows.Sort(CompareRows);
        }
        else
        {
            rows.Sort((left, right) =>
            {
                int result = 0;

                foreach (ScheduleSortRule? rule in rules)
                {
                    if (rule is null || rule.Column == RebarScheduleColumnKey.RowNumber)
                    {
                        continue;
                    }

                    result = CompareByColumn(left, right, rule.Column);
                    if (result != 0)
                    {
                        return rule.Ascending ? result : -result;
                    }
                }

                return CompareRows(left, right);
            });
        }

        AssignRowNumbers(rows);

        return rows;
    }

    /// <summary>
    /// Filters <paramref name="rows"/> with every active
    /// (<see cref="ScheduleFilterOperator.None"/> excluded) rule. Rules are ANDed.
    /// Text columns use case-insensitive matching; numeric columns use numeric
    /// comparisons with invariant/culture-tolerant parsing.
    /// </summary>
    public static List<RebarScheduleRow> ApplyFilters(
        IReadOnlyList<RebarScheduleRow> rows,
        IReadOnlyList<ScheduleFilterRule>? filters)
    {
        if (rows is null || rows.Count == 0)
        {
            return [];
        }

        if (filters is null || filters.Count == 0)
        {
            return [.. rows.Where(static row => row is not null)];
        }

        var result = new List<RebarScheduleRow>(rows.Count);

        foreach (RebarScheduleRow? row in rows)
        {
            if (row is null)
            {
                continue;
            }

            bool include = true;

            foreach (ScheduleFilterRule? rule in filters)
            {
                if (rule is null || rule.Operator == ScheduleFilterOperator.None)
                {
                    continue;
                }

                if (!MatchesRule(row, rule))
                {
                    include = false;
                    break;
                }
            }

            if (include)
            {
                result.Add(row);
            }
        }

        return result;
    }

    /// <summary>Grouping / weight recomputation shared by both <c>BuildRows</c> overloads.</summary>
    private static List<RebarScheduleRow> BuildRowsCore(
        IReadOnlyList<RebarScheduleRow> rawRows,
        bool groupByHostAndBar,
        double steelDensityKgPerM3)
    {
        if (rawRows is null || rawRows.Count == 0)
        {
            return [];
        }

        List<RebarScheduleRow> rows;

        if (groupByHostAndBar)
        {
            rows = [];
            var byKey = new Dictionary<BarKey, RebarScheduleRow>();

            foreach (RebarScheduleRow? raw in rawRows)
            {
                if (raw is null)
                {
                    continue;
                }

                BarKey key = BarKey.From(raw);

                if (byKey.TryGetValue(key, out RebarScheduleRow? existing))
                {
                    existing.Quantity += raw.Quantity;
                    existing.TotalLengthM += EffectiveTotalLengthM(raw);

                    if (string.IsNullOrEmpty(existing.BarType))
                    {
                        existing.BarType = raw.BarType;
                    }

                    existing.SpacingMm ??= raw.SpacingMm;
                    existing.DimFMm ??= raw.DimFMm;
                    continue;
                }

                RebarScheduleRow copy = Clone(raw);
                copy.TotalLengthM = EffectiveTotalLengthM(raw);
                rows.Add(copy);
                byKey[key] = copy;
            }
        }
        else
        {
            rows = [];
            foreach (RebarScheduleRow? raw in rawRows)
            {
                if (raw is null)
                {
                    continue;
                }

                RebarScheduleRow copy = Clone(raw);
                copy.TotalLengthM = EffectiveTotalLengthM(raw);
                rows.Add(copy);
            }
        }

        foreach (RebarScheduleRow row in rows)
        {
            row.UnitWeightKgPerM =
                ComputeUnitWeightKgPerM(row.BarDiameterMm, steelDensityKgPerM3);
            row.TotalWeightKg =
                ComputeTotalWeightKg(row.BarDiameterMm, row.TotalLengthM, steelDensityKgPerM3);
        }

        return rows;
    }

    private static void AssignRowNumbers(List<RebarScheduleRow> rows)
    {
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].RowNumber = i + 1;
        }
    }

    private static bool MatchesRule(RebarScheduleRow row, ScheduleFilterRule rule)
    {
        if (IsNumericColumn(rule.Column) &&
            TryGetNumeric(row, rule.Column, out double actual) &&
            TryParseNumber(rule.Value, out double expected))
        {
            switch (rule.Operator)
            {
                case ScheduleFilterOperator.Equals:
                    return Math.Abs(actual - expected) < 1e-9;
                case ScheduleFilterOperator.NotEquals:
                    return Math.Abs(actual - expected) >= 1e-9;
                case ScheduleFilterOperator.GreaterThan:
                    return actual > expected;
                case ScheduleFilterOperator.GreaterOrEqual:
                    return actual >= expected;
                case ScheduleFilterOperator.LessThan:
                    return actual < expected;
                case ScheduleFilterOperator.LessOrEqual:
                    return actual <= expected;
            }
        }

        string text = GetText(row, rule.Column);
        string target = (rule.Value ?? string.Empty).Trim();

        switch (rule.Operator)
        {
            case ScheduleFilterOperator.Equals:
                return string.Equals(text, target, StringComparison.OrdinalIgnoreCase);
            case ScheduleFilterOperator.NotEquals:
                return !string.Equals(text, target, StringComparison.OrdinalIgnoreCase);
            case ScheduleFilterOperator.Contains:
                return text.Contains(target, StringComparison.OrdinalIgnoreCase);
            case ScheduleFilterOperator.NotContains:
                return !text.Contains(target, StringComparison.OrdinalIgnoreCase);
            case ScheduleFilterOperator.BeginsWith:
                return text.StartsWith(target, StringComparison.OrdinalIgnoreCase);
            case ScheduleFilterOperator.GreaterThan:
            case ScheduleFilterOperator.GreaterOrEqual:
            case ScheduleFilterOperator.LessThan:
            case ScheduleFilterOperator.LessOrEqual:
                if (TryParseNumber(text, out double leftValue) &&
                    TryParseNumber(target, out double rightValue))
                {
                    return rule.Operator switch
                    {
                        ScheduleFilterOperator.GreaterThan => leftValue > rightValue,
                        ScheduleFilterOperator.GreaterOrEqual => leftValue >= rightValue,
                        ScheduleFilterOperator.LessThan => leftValue < rightValue,
                        _ => leftValue <= rightValue
                    };
                }

                int ordinal = CompareText(text, target);
                return rule.Operator switch
                {
                    ScheduleFilterOperator.GreaterThan => ordinal > 0,
                    ScheduleFilterOperator.GreaterOrEqual => ordinal >= 0,
                    ScheduleFilterOperator.LessThan => ordinal < 0,
                    _ => ordinal <= 0
                };
            default:
                return true;
        }
    }

    private static bool TryParseNumber(string? value, out double parsed)
    {
        parsed = 0.0;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        const NumberStyles styles = NumberStyles.Float | NumberStyles.AllowThousands;

        return double.TryParse(value.Trim(), styles, CultureInfo.InvariantCulture, out parsed)
            || double.TryParse(value.Trim(), styles, CultureInfo.CurrentCulture, out parsed);
    }

    /// <summary>Columns whose values are compared numerically by filters and sorting.</summary>
    private static bool IsNumericColumn(RebarScheduleColumnKey key) => key switch
    {
        RebarScheduleColumnKey.BarDiameter => true,
        RebarScheduleColumnKey.SpacingMm => true,
        RebarScheduleColumnKey.DimA => true,
        RebarScheduleColumnKey.DimB => true,
        RebarScheduleColumnKey.DimC => true,
        RebarScheduleColumnKey.DimD => true,
        RebarScheduleColumnKey.DimE => true,
        RebarScheduleColumnKey.DimF => true,
        RebarScheduleColumnKey.BarLengthMm => true,
        RebarScheduleColumnKey.Quantity => true,
        RebarScheduleColumnKey.TotalLengthM => true,
        RebarScheduleColumnKey.UnitWeightKgPerM => true,
        RebarScheduleColumnKey.TotalWeightKg => true,
        _ => false
    };

    private static bool TryGetNumeric(RebarScheduleRow row, RebarScheduleColumnKey key, out double value)
    {
        double? optional = key switch
        {
            RebarScheduleColumnKey.BarDiameter => row.BarDiameterMm,
            RebarScheduleColumnKey.SpacingMm => row.SpacingMm,
            RebarScheduleColumnKey.DimA => row.DimAMm,
            RebarScheduleColumnKey.DimB => row.DimBMm,
            RebarScheduleColumnKey.DimC => row.DimCMm,
            RebarScheduleColumnKey.DimD => row.DimDMm,
            RebarScheduleColumnKey.DimE => row.DimEMm,
            RebarScheduleColumnKey.DimF => row.DimFMm,
            RebarScheduleColumnKey.BarLengthMm => row.BarLengthMm,
            RebarScheduleColumnKey.Quantity => (double)row.Quantity,
            RebarScheduleColumnKey.TotalLengthM => row.TotalLengthM,
            RebarScheduleColumnKey.UnitWeightKgPerM => row.UnitWeightKgPerM,
            RebarScheduleColumnKey.TotalWeightKg => row.TotalWeightKg,
            _ => null
        };

        value = optional ?? 0.0;
        return optional.HasValue;
    }

    /// <summary>Text value of one schedule cell, used by text filters and sorting.</summary>
    private static string GetText(RebarScheduleRow row, RebarScheduleColumnKey key) => key switch
    {
        RebarScheduleColumnKey.RowNumber => row.RowNumber.ToString(CultureInfo.InvariantCulture),
        RebarScheduleColumnKey.HostMark => row.HostMark ?? string.Empty,
        RebarScheduleColumnKey.Partition => row.Partition ?? string.Empty,
        RebarScheduleColumnKey.RebarNumber => row.RebarNumber ?? string.Empty,
        RebarScheduleColumnKey.BarType => row.BarType ?? string.Empty,
        RebarScheduleColumnKey.BarDiameter =>
            row.BarDiameterMm.ToString(CultureInfo.InvariantCulture),
        RebarScheduleColumnKey.SpacingMm => FormatNumber(row.SpacingMm),
        RebarScheduleColumnKey.ShapeCode => row.ShapeCode ?? string.Empty,
        RebarScheduleColumnKey.BendingDetailNative => row.ShapeCode ?? string.Empty,
        RebarScheduleColumnKey.Quantity => row.Quantity.ToString(CultureInfo.InvariantCulture),
        RebarScheduleColumnKey.DimA => FormatNumber(row.DimAMm),
        RebarScheduleColumnKey.DimB => FormatNumber(row.DimBMm),
        RebarScheduleColumnKey.DimC => FormatNumber(row.DimCMm),
        RebarScheduleColumnKey.DimD => FormatNumber(row.DimDMm),
        RebarScheduleColumnKey.DimE => FormatNumber(row.DimEMm),
        RebarScheduleColumnKey.DimF => FormatNumber(row.DimFMm),
        RebarScheduleColumnKey.BarLengthMm => row.BarLengthMm.ToString(CultureInfo.InvariantCulture),
        RebarScheduleColumnKey.TotalLengthM => FormatNumber(row.TotalLengthM),
        RebarScheduleColumnKey.UnitWeightKgPerM => FormatNumber(row.UnitWeightKgPerM),
        RebarScheduleColumnKey.TotalWeightKg => FormatNumber(row.TotalWeightKg),
        RebarScheduleColumnKey.Comments => row.Comments ?? string.Empty,
        _ => string.Empty
    };

    private static string FormatNumber(double? value) =>
        value.HasValue ? value.Value.ToString(CultureInfo.InvariantCulture) : string.Empty;

    private static int CompareByColumn(RebarScheduleRow? left, RebarScheduleRow? right, RebarScheduleColumnKey key)
    {
        if (ReferenceEquals(left, right))
        {
            return 0;
        }

        if (left is null)
        {
            return -1;
        }

        if (right is null)
        {
            return 1;
        }

        if (IsNumericColumn(key))
        {
            bool hasLeft = TryGetNumeric(left, key, out double leftValue);
            bool hasRight = TryGetNumeric(right, key, out double rightValue);

            if (!hasLeft || !hasRight)
            {
                // Rows without a value for this column group together after the rest.
                return hasLeft ? -1 : hasRight ? 1 : 0;
            }

            return leftValue.CompareTo(rightValue);
        }

        return CompareText(GetText(left, key), GetText(right, key));
    }

    /// <summary>
    /// Totals per bar diameter, sorted by diameter ascending.
    /// </summary>
    public static List<DiameterWeightSummary> SummarizeByDiameter(
        IReadOnlyList<RebarScheduleRow> rows)
    {
        if (rows is null || rows.Count == 0)
        {
            return [];
        }

        var buckets = new Dictionary<double, (int Bars, double LengthM, double WeightKg)>();

        foreach (RebarScheduleRow? row in rows)
        {
            if (row is null)
            {
                continue;
            }

            double diameter = Math.Round(row.BarDiameterMm, 1, MidpointRounding.AwayFromZero);
            buckets.TryGetValue(diameter, out var acc);

            buckets[diameter] = (
                acc.Bars + row.Quantity,
                acc.LengthM + row.TotalLengthM,
                acc.WeightKg + row.TotalWeightKg);
        }

        return [.. buckets
            .OrderBy(pair => pair.Key)
            .Select(pair => new DiameterWeightSummary(
                pair.Key,
                pair.Value.Bars,
                pair.Value.LengthM,
                pair.Value.WeightKg))];
    }

    /// <summary>
    /// Total length of a row in metres. Falls back to <c>Quantity × BarLengthMm</c>
    /// when the caller did not fill <see cref="RebarScheduleRow.TotalLengthM"/>.
    /// </summary>
    private static double EffectiveTotalLengthM(RebarScheduleRow row)
    {
        if (row.TotalLengthM > 0.0)
        {
            return row.TotalLengthM;
        }

        if (row.BarLengthMm <= 0.0 || row.Quantity <= 0)
        {
            return 0.0;
        }

        return row.Quantity * row.BarLengthMm / 1000.0;
    }

    private static RebarScheduleRow Clone(RebarScheduleRow source) => new()
    {
        RowNumber = source.RowNumber,
        HostMark = source.HostMark,
        Partition = source.Partition,
        RebarNumber = source.RebarNumber,
        BarType = source.BarType,
        BarDiameterMm = source.BarDiameterMm,
        SpacingMm = source.SpacingMm,
        ShapeCode = source.ShapeCode,
        Quantity = source.Quantity,
        DimAMm = source.DimAMm,
        DimBMm = source.DimBMm,
        DimCMm = source.DimCMm,
        DimDMm = source.DimDMm,
        DimEMm = source.DimEMm,
        DimFMm = source.DimFMm,
        BarLengthMm = source.BarLengthMm,
        TotalLengthM = source.TotalLengthM,
        UnitWeightKgPerM = source.UnitWeightKgPerM,
        TotalWeightKg = source.TotalWeightKg,
        Comments = source.Comments,
        ShapePoints2D = source.ShapePoints2D is null
            ? []
            : [.. source.ShapePoints2D]
    };

    private static int CompareRows(RebarScheduleRow? x, RebarScheduleRow? y)
    {
        if (ReferenceEquals(x, y))
        {
            return 0;
        }

        if (x is null)
        {
            return -1;
        }

        if (y is null)
        {
            return 1;
        }

        int result = CompareText(x.HostMark, y.HostMark);
        if (result != 0)
        {
            return result;
        }

        result = CompareText(x.Partition, y.Partition);
        if (result != 0)
        {
            return result;
        }

        result = CompareText(x.RebarNumber, y.RebarNumber);
        if (result != 0)
        {
            return result;
        }

        result = x.BarDiameterMm.CompareTo(y.BarDiameterMm);
        if (result != 0)
        {
            return result;
        }

        return CompareText(x.ShapeCode, y.ShapeCode);
    }

    /// <summary>
    /// Ordinal, case-insensitive comparison that orders embedded digit runs
    /// numerically, so <c>"B2"</c> sorts before <c>"B10"</c>.
    /// </summary>
    private static int CompareText(string? left, string? right)
    {
        if (ReferenceEquals(left, right))
        {
            return 0;
        }

        left ??= string.Empty;
        right ??= string.Empty;

        int i = 0;
        int j = 0;

        while (i < left.Length && j < right.Length)
        {
            if (char.IsAsciiDigit(left[i]) && char.IsAsciiDigit(right[j]))
            {
                int startLeft = i;
                int startRight = j;

                while (i < left.Length && char.IsAsciiDigit(left[i]))
                {
                    i++;
                }

                while (j < right.Length && char.IsAsciiDigit(right[j]))
                {
                    j++;
                }

                string digitsLeft = left[startLeft..i].TrimStart('0');
                string digitsRight = right[startRight..j].TrimStart('0');

                if (digitsLeft.Length != digitsRight.Length)
                {
                    return digitsLeft.Length < digitsRight.Length ? -1 : 1;
                }

                int numeric = string.CompareOrdinal(digitsLeft, digitsRight);
                if (numeric != 0)
                {
                    return numeric;
                }

                continue;
            }

            char charLeft = char.ToUpperInvariant(left[i]);
            char charRight = char.ToUpperInvariant(right[j]);

            if (charLeft != charRight)
            {
                return charLeft < charRight ? -1 : 1;
            }

            i++;
            j++;
        }

        return (left.Length - i).CompareTo(right.Length - j);
    }

    /// <summary>
    /// Case-insensitive identity of one bar mark, used to merge duplicate rows.
    /// </summary>
    private readonly record struct BarKey(
        string HostMark,
        string Partition,
        string RebarNumber,
        string ShapeCode,
        double BarDiameterMm,
        double BarLengthMm)
    {
        public static BarKey From(RebarScheduleRow row) => new(
            Normalize(row.HostMark),
            Normalize(row.Partition),
            Normalize(row.RebarNumber),
            Normalize(row.ShapeCode),
            Math.Round(row.BarDiameterMm, 1, MidpointRounding.AwayFromZero),
            Math.Round(row.BarLengthMm, 0, MidpointRounding.AwayFromZero));

        private static string Normalize(string? value) =>
            value?.Trim().ToUpperInvariant() ?? string.Empty;
    }
}
