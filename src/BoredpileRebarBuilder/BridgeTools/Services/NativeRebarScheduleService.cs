using Autodesk.Revit.DB;
using BoredpileRebarBuilder.BridgeTools.Models;
using System.Globalization;
using System.Text;

namespace BoredpileRebarBuilder.BridgeTools.Services;

/// <summary>
/// Builds a real Revit rebar <see cref="ViewSchedule"/> from the enabled schedule
/// columns. Column keys are mapped to native schedulable fields so the result stays
/// a live, editable Revit schedule (no hard-coded table image).
/// </summary>
public static class NativeRebarScheduleService
{
    private const string DefaultScheduleName = "Rebar Schedule";
    private const int MaxScheduleNameLength = 240;
    private const double MmPerFoot = 304.8;
    private const double MetresPerFoot = 0.3048;

    /// <summary>
    /// Revit rejects these characters in element names.
    /// </summary>
    private static readonly char[] ForbiddenNameChars =
    [
        '\\', ':', '{', '}', '[', ']', '|', ';', '<', '>', '?', '\'', '`', '~', '"'
    ];

    /// <summary>
    /// Creates a native rebar schedule, maps every enabled column to the matching
    /// schedulable field, applies headings/widths, alignment, totals / min / max, filters,
    /// sorting/grouping and grand totals, and reports the created schedule through
    /// <paramref name="result"/>.
    /// </summary>
    public static ViewSchedule CreateNativeSchedule(
        Document doc,
        RebarScheduleOptions options,
        RebarScheduleResult result)
    {
        ArgumentNullException.ThrowIfNull(doc);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(result);

        ViewSchedule schedule = ViewSchedule.CreateSchedule(
            doc,
            new ElementId(BuiltInCategory.OST_Rebar));

        TryRenameSchedule(doc, schedule, options.ScheduleName);

        ScheduleDefinition definition = schedule.Definition;
        IList<SchedulableField> availableFields = definition.GetSchedulableFields();

        var addedKeys = new HashSet<string>(StringComparer.Ordinal);
        var addedFields = new Dictionary<RebarScheduleColumnKey, ScheduleField>();

        foreach (RebarScheduleColumnConfig column in options.Columns
                     .Where(column => column.Enabled)
                     .OrderBy(column => column.Order))
        {
            bool partitionAlreadyAdded = addedFields.ContainsKey(RebarScheduleColumnKey.Partition);

            SchedulableField? schedulable = ResolveField(
                column.Key,
                availableFields,
                doc,
                partitionAlreadyAdded,
                out string? missingNote);

            if (schedulable is null)
            {
                if (!string.IsNullOrWhiteSpace(missingNote))
                {
                    result.Notes.Add(missingNote);
                }

                continue;
            }

            ScheduleField? field = TryAddField(definition, schedulable, doc, addedKeys);
            if (field is null)
            {
                continue;
            }

            addedFields[column.Key] = field;
            ApplyFieldSettings(field, column);
        }

        ApplyFilters(definition, options, addedFields, result);
        ApplyGrouping(definition, options, addedFields, result);
        ApplyGrandTotals(definition, options);

        result.CreatedScheduleIdValue = schedule.Id.Value;
        result.CreatedScheduleName = schedule.Name;

        return schedule;
    }

    private static void ApplyFieldSettings(
        ScheduleField field,
        RebarScheduleColumnConfig column)
    {
        // Hidden columns stay in the schedule so they can drive grouping/filtering or
        // feed a formula while not widening the visible table (used by Partition).
        try
        {
            field.IsHidden = column.IsHidden;
        }
        catch
        {
            // Hiding is cosmetic; a failure must not break schedule creation.
        }

        if (!string.IsNullOrWhiteSpace(column.Header))
        {
            try
            {
                field.ColumnHeading = column.Header;
            }
            catch
            {
                // Some computed fields (for example the bending detail vector image)
                // reject custom headings; the native heading is kept instead.
            }
        }

        if (column.WidthMm > 0.0)
        {
            try
            {
                field.GridColumnWidth = Math.Clamp(column.WidthMm, 10.0, 150.0) / MmPerFoot;
            }
            catch
            {
                // Fields that cannot be resized keep their default width.
            }
        }

        try
        {
            field.HorizontalAlignment = column.Alignment switch
            {
                ScheduleColumnAlignment.Center => ScheduleHorizontalAlignment.Center,
                ScheduleColumnAlignment.Right => ScheduleHorizontalAlignment.Right,
                _ => ScheduleHorizontalAlignment.Left
            };
        }
        catch
        {
            // Alignment is cosmetic; a failure must not break schedule creation.
        }

        // Totals / min / max are applied per column so the user can choose them in the
        // column settings instead of relying on the column key alone.
        try
        {
            field.DisplayType = column.TotalMode switch
            {
                ScheduleTotalMode.Totals when field.CanTotal() => ScheduleFieldDisplayType.Totals,
                ScheduleTotalMode.Min when field.CanDisplayMinMax() => ScheduleFieldDisplayType.Min,
                ScheduleTotalMode.Max when field.CanDisplayMinMax() => ScheduleFieldDisplayType.Max,
                _ => ScheduleFieldDisplayType.Standard
            };
        }
        catch
        {
            // Totals are cosmetic; a failure must not break schedule creation.
        }
    }

    /// <summary>
    /// Applies the configured filter rules to the new schedule. Filters are added only
    /// for columns that actually exist in the schedule, and every rejection is reported
    /// to the caller instead of aborting schedule creation.
    /// </summary>
    private static void ApplyFilters(
        ScheduleDefinition definition,
        RebarScheduleOptions options,
        Dictionary<RebarScheduleColumnKey, ScheduleField> addedFields,
        RebarScheduleResult result)
    {
        var filters = options.Filters;
        if (filters is not { Count: > 0 })
        {
            return;
        }

        foreach (ScheduleFilterRule rule in filters)
        {
            if (rule is null || rule.Operator == ScheduleFilterOperator.None)
            {
                continue;
            }

            string label = GetColumnLabel(options, rule.Column);

            if (!addedFields.TryGetValue(rule.Column, out ScheduleField? field))
            {
                result.Warnings.Add(
                    $"Filter untuk kolom '{label}' tidak dapat diterapkan karena kolom tersebut " +
                    "belum diaktifkan pada pengaturan jadwal. Aktifkan kolomnya terlebih dahulu " +
                    "agar filter bisa dipakai di jadwal Revit.");
                continue;
            }

            if (!TryCreateFilter(field, rule, out ScheduleFilter? filter))
            {
                result.Warnings.Add(
                    $"Filter pada kolom '{label}' dilewati karena nilai '{rule.Value}' kosong " +
                    "atau bukan angka yang valid untuk kolom tersebut.");
                continue;
            }

            try
            {
                definition.AddFilter(filter!);
            }
            catch
            {
                result.Warnings.Add(
                    $"Revit menolak filter '{rule.Operator}' pada kolom '{label}'. " +
                    "Tipe filter tersebut kemungkinan tidak cocok dengan tipe field kolom, " +
                    "sehingga filter dilewati.");
            }
        }
    }

    /// <summary>
    /// Builds a native <see cref="ScheduleFilter"/> from a rule, converting millimetre /
    /// metre values to the internal feet units Revit expects.
    /// </summary>
    private static bool TryCreateFilter(
        ScheduleField field,
        ScheduleFilterRule rule,
        out ScheduleFilter? filter)
    {
        filter = null;

        ScheduleFilterType filterType = MapFilterType(rule.Operator);
        string rawValue = rule.Value?.Trim() ?? string.Empty;

        switch (rule.Column)
        {
            case RebarScheduleColumnKey.Quantity:
            {
                if (!TryParseInteger(rawValue, out int quantity))
                {
                    return false;
                }

                filter = new ScheduleFilter(field.FieldId, filterType, quantity);
                return true;
            }

            // Millimetre-based length / diameter / spacing fields.
            case RebarScheduleColumnKey.BarDiameter:
            case RebarScheduleColumnKey.SpacingMm:
            case RebarScheduleColumnKey.DimA:
            case RebarScheduleColumnKey.DimB:
            case RebarScheduleColumnKey.DimC:
            case RebarScheduleColumnKey.DimD:
            case RebarScheduleColumnKey.DimE:
            case RebarScheduleColumnKey.DimF:
            case RebarScheduleColumnKey.BarLengthMm:
            {
                if (!TryParseNumber(rawValue, out double millimetres))
                {
                    return false;
                }

                filter = new ScheduleFilter(field.FieldId, filterType, millimetres / MmPerFoot);
                return true;
            }

            case RebarScheduleColumnKey.TotalLengthM:
            {
                if (!TryParseNumber(rawValue, out double metres))
                {
                    return false;
                }

                filter = new ScheduleFilter(field.FieldId, filterType, metres / MetresPerFoot);
                return true;
            }

            // Unit-based weights are not lengths in Revit, so pass the value through.
            case RebarScheduleColumnKey.UnitWeightKgPerM:
            case RebarScheduleColumnKey.TotalWeightKg:
            {
                if (!TryParseNumber(rawValue, out double value))
                {
                    return false;
                }

                filter = new ScheduleFilter(field.FieldId, filterType, value);
                return true;
            }

            // Text fields (Partition, BarType, RebarNumber, ShapeCode, HostMark, Comments...).
            default:
                filter = new ScheduleFilter(field.FieldId, filterType, rawValue);
                return true;
        }
    }

    private static ScheduleFilterType MapFilterType(ScheduleFilterOperator filterOperator) =>
        filterOperator switch
        {
            ScheduleFilterOperator.Equals => ScheduleFilterType.Equal,
            ScheduleFilterOperator.NotEquals => ScheduleFilterType.NotEqual,
            ScheduleFilterOperator.Contains => ScheduleFilterType.Contains,
            ScheduleFilterOperator.NotContains => ScheduleFilterType.NotContains,
            ScheduleFilterOperator.BeginsWith => ScheduleFilterType.BeginsWith,
            ScheduleFilterOperator.GreaterThan => ScheduleFilterType.GreaterThan,
            ScheduleFilterOperator.GreaterOrEqual => ScheduleFilterType.GreaterThanOrEqual,
            ScheduleFilterOperator.LessThan => ScheduleFilterType.LessThan,
            ScheduleFilterOperator.LessOrEqual => ScheduleFilterType.LessThanOrEqual,
            _ => ScheduleFilterType.Equal
        };

    private static bool TryParseInteger(string text, out int value) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
        || int.TryParse(text, NumberStyles.Integer, CultureInfo.CurrentCulture, out value);

    private static bool TryParseNumber(string text, out double value) =>
        double.TryParse(
            text,
            NumberStyles.Float | NumberStyles.AllowThousands,
            CultureInfo.InvariantCulture,
            out value)
        || double.TryParse(
            text,
            NumberStyles.Float | NumberStyles.AllowThousands,
            CultureInfo.CurrentCulture,
            out value);

    private static string GetColumnLabel(RebarScheduleOptions options, RebarScheduleColumnKey key)
    {
        if (options.Columns is { } columns)
        {
            foreach (RebarScheduleColumnConfig column in columns)
            {
                if (column is not null
                    && column.Key == key
                    && !string.IsNullOrWhiteSpace(column.Header))
                {
                    return column.Header.Trim();
                }
            }
        }

        return key.ToString();
    }

    private static void ApplyGrouping(
        ScheduleDefinition definition,
        RebarScheduleOptions options,
        Dictionary<RebarScheduleColumnKey, ScheduleField> addedFields,
        RebarScheduleResult result)
    {
        var sortRules = options.SortRules;
        bool hasSortRules = sortRules is { Count: > 0 };

        try
        {
            // Grouping (header/footer rows) only takes effect when the schedule is not
            // itemized; explicit sort rules also group, so itemize only when neither is used.
            definition.IsItemized = !(hasSortRules || options.GroupByHostAndBar);
        }
        catch
        {
            // Grouping is optional; the schedule stays usable without it.
            return;
        }

        if (sortRules is { Count: > 0 })
        {
            ApplySortRules(definition, options, sortRules, addedFields, result);
            return;
        }

        if (!options.GroupByHostAndBar)
        {
            return;
        }

        if (addedFields.TryGetValue(RebarScheduleColumnKey.Partition, out ScheduleField? partition))
        {
            AddSortGroupField(definition, partition, "Partition", result);
        }

        if (addedFields.TryGetValue(RebarScheduleColumnKey.RebarNumber, out ScheduleField? rebarNumber))
        {
            AddSortGroupField(definition, rebarNumber, "Nomor Tulangan", result);
        }
    }

    /// <summary>
    /// Applies the user-defined sort/group rules in order, skipping columns that are not
    /// part of the schedule and duplicate fields.
    /// </summary>
    private static void ApplySortRules(
        ScheduleDefinition definition,
        RebarScheduleOptions options,
        IReadOnlyList<ScheduleSortRule> sortRules,
        Dictionary<RebarScheduleColumnKey, ScheduleField> addedFields,
        RebarScheduleResult result)
    {
        var appliedFieldIds = new HashSet<int>();

        foreach (ScheduleSortRule rule in sortRules)
        {
            if (rule is null || !addedFields.TryGetValue(rule.Column, out ScheduleField? field))
            {
                continue;
            }

            int fieldIdValue;
            try
            {
                fieldIdValue = field.FieldId.IntegerValue;
            }
            catch
            {
                continue;
            }

            if (!appliedFieldIds.Add(fieldIdValue))
            {
                continue;
            }

            string label = GetColumnLabel(options, rule.Column);

            var sortGroup = new ScheduleSortGroupField(
                field.FieldId,
                rule.Ascending ? ScheduleSortOrder.Ascending : ScheduleSortOrder.Descending);

            try
            {
                sortGroup.ShowHeader = rule.ShowHeader;
            }
            catch
            {
                // Header rows are optional.
            }

            try
            {
                sortGroup.ShowFooter = rule.ShowFooter;
            }
            catch
            {
                // Footer rows are optional.
            }

            try
            {
                sortGroup.ShowBlankLine = rule.BlankLine;
            }
            catch
            {
                // Blank separator lines are optional.
            }

            try
            {
                definition.AddSortGroupField(sortGroup);
            }
            catch
            {
                result.Notes.Add(
                    $"Pengurutan/grouping berdasarkan '{label}' tidak dapat diterapkan pada jadwal Revit.");
            }
        }
    }

    private static void AddSortGroupField(
        ScheduleDefinition definition,
        ScheduleField field,
        string label,
        RebarScheduleResult result)
    {
        try
        {
            definition.AddSortGroupField(
                new ScheduleSortGroupField(field.FieldId, ScheduleSortOrder.Ascending));
        }
        catch
        {
            result.Notes.Add(
                $"Pengurutan/grouping berdasarkan '{label}' tidak dapat diterapkan pada jadwal Revit.");
        }
    }

    private static void ApplyGrandTotals(ScheduleDefinition definition, RebarScheduleOptions options)
    {
        try
        {
            definition.ShowGrandTotal = options.ShowGrandTotals;
        }
        catch
        {
            // Grand totals require at least one totalable field.
        }

        try
        {
            definition.ShowGrandTotalCount = options.ShowGrandTotals;
        }
        catch
        {
            // Optional display flag.
        }

        try
        {
            definition.ShowGrandTotalTitle = options.ShowGrandTotals;
        }
        catch
        {
            // Optional display flag.
        }
    }

    private static SchedulableField? ResolveField(
        RebarScheduleColumnKey key,
        IList<SchedulableField> availableFields,
        Document doc,
        bool partitionAlreadyAdded,
        out string? missingNote)
    {
        missingNote = null;

        switch (key)
        {
            case RebarScheduleColumnKey.BendingDetailNative:
            {
                SchedulableField? bendingDetail = FindBendingDetailField(availableFields, doc);
                if (bendingDetail is null)
                {
                    missingNote =
                        "Kolom 'Bending Detail' (gambar bentuk tulangan native Revit) tidak tersedia " +
                        "pada daftar field jadwal Revit; kolom ini dilewati. " +
                        "Gunakan ekspor 2D/CSV untuk pratinjau bentuk tulangan.";
                }

                return bendingDetail;
            }

            case RebarScheduleColumnKey.Partition:
                return FindByParameter(availableFields, BuiltInParameter.NUMBER_PARTITION_PARAM);

            case RebarScheduleColumnKey.RebarNumber:
                return FindByParameter(availableFields, BuiltInParameter.REBAR_NUMBER)
                       ?? FindByParameter(availableFields, BuiltInParameter.REBAR_ELEM_SCHEDULE_MARK);

            case RebarScheduleColumnKey.BarType:
                return FindByParameter(availableFields, BuiltInParameter.ELEM_TYPE_PARAM)
                       ?? FindByNameEquals(availableFields, doc, "Type");

            case RebarScheduleColumnKey.BarDiameter:
                return FindByParameter(availableFields, BuiltInParameter.REBAR_BAR_DIAMETER)
                       ?? FindByParameter(availableFields, BuiltInParameter.ELEM_TYPE_PARAM);

            case RebarScheduleColumnKey.SpacingMm:
                return FindByParameter(availableFields, BuiltInParameter.REBAR_ELEM_BAR_SPACING)
                       ?? FindByNameEquals(availableFields, doc, "Spacing");

            case RebarScheduleColumnKey.ShapeCode:
                return FindByParameter(availableFields, BuiltInParameter.REBAR_SHAPE);

            case RebarScheduleColumnKey.Quantity:
                return FindByParameter(availableFields, BuiltInParameter.REBAR_ELEM_QUANTITY_OF_BARS);

            case RebarScheduleColumnKey.DimA:
                return FindByNameEquals(availableFields, doc, "A");

            case RebarScheduleColumnKey.DimB:
                return FindByNameEquals(availableFields, doc, "B");

            case RebarScheduleColumnKey.DimC:
                return FindByNameEquals(availableFields, doc, "C");

            case RebarScheduleColumnKey.DimD:
                return FindByNameEquals(availableFields, doc, "D");

            case RebarScheduleColumnKey.DimE:
                return FindByNameEquals(availableFields, doc, "E");

            case RebarScheduleColumnKey.DimF:
                return FindByNameEquals(availableFields, doc, "F");

            case RebarScheduleColumnKey.BarLengthMm:
                return FindByParameter(availableFields, BuiltInParameter.REBAR_ELEM_LENGTH);

            case RebarScheduleColumnKey.TotalLengthM:
                return FindByParameter(availableFields, BuiltInParameter.REBAR_ELEM_TOTAL_LENGTH);

            case RebarScheduleColumnKey.Comments:
                return FindByParameter(availableFields, BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS);

            case RebarScheduleColumnKey.HostMark:
                return FindByNameContains(availableFields, doc, "Host Mark")
                       ?? FindByParameter(availableFields, BuiltInParameter.REBAR_ELEM_HOST_MARK)
                       ?? (partitionAlreadyAdded
                           ? null
                           : FindByParameter(availableFields, BuiltInParameter.NUMBER_PARTITION_PARAM));

            case RebarScheduleColumnKey.UnitWeightKgPerM:
                // Native Revit 2027+ field on the rebar bar type.
                return FindByNameContains(availableFields, doc, "Bar Mass per Unit Length");

            case RebarScheduleColumnKey.TotalWeightKg:
                // Native Revit 2027+ field: total reinforcement mass of the scheduled bars.
                return FindByNameContains(availableFields, doc, "Reinforcement Mass");

            default:
                // RowNumber is a computed/export column without a matching native field.
                return null;
        }
    }

    private static SchedulableField? FindBendingDetailField(
        IList<SchedulableField> availableFields,
        Document doc)
    {
        // Revit 2024-2027 exposes the vector bending detail as a native schedulable
        // field named "Bending Detail" (no parameter id).
        SchedulableField? bendingDetail = FindByNameContains(
            availableFields,
            doc,
            "Bending Detail",
            "BendingDetail");

        if (bendingDetail is not null)
        {
            return bendingDetail;
        }

        // Older versions only offered the raster "Shape Image" field.
        return FindByParameter(availableFields, BuiltInParameter.REBAR_SHAPE_IMAGE)
               ?? FindByNameContains(availableFields, doc, "Shape Image", "Image");
    }

    private static SchedulableField? FindByParameter(
        IList<SchedulableField> availableFields,
        BuiltInParameter parameter)
    {
        long targetValue = new ElementId(parameter).Value;

        foreach (SchedulableField field in availableFields)
        {
            try
            {
                if (field.ParameterId is not null && field.ParameterId.Value == targetValue)
                {
                    return field;
                }
            }
            catch
            {
                // Fields without a parameter id cannot match a built-in parameter.
            }
        }

        return null;
    }

    private static SchedulableField? FindByNameContains(
        IList<SchedulableField> availableFields,
        Document doc,
        params string[] tokens)
    {
        foreach (SchedulableField field in availableFields)
        {
            string name = GetFieldName(field, doc);
            if (name.Length == 0)
            {
                continue;
            }

            foreach (string token in tokens)
            {
                if (name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return field;
                }
            }
        }

        return null;
    }

    private static SchedulableField? FindByNameEquals(
        IList<SchedulableField> availableFields,
        Document doc,
        string expectedName)
    {
        foreach (SchedulableField field in availableFields)
        {
            string name = GetFieldName(field, doc).Trim();
            if (name.Equals(expectedName, StringComparison.OrdinalIgnoreCase))
            {
                return field;
            }
        }

        return null;
    }

    private static string GetFieldName(SchedulableField field, Document doc)
    {
        try
        {
            return field.GetName(doc) ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static ScheduleField? TryAddField(
        ScheduleDefinition definition,
        SchedulableField schedulable,
        Document doc,
        HashSet<string> addedKeys)
    {
        string key = BuildFieldKey(schedulable, doc);
        if (!addedKeys.Add(key))
        {
            return null;
        }

        try
        {
            return definition.AddField(schedulable);
        }
        catch
        {
            addedKeys.Remove(key);
            return null;
        }
    }

    private static string BuildFieldKey(SchedulableField field, Document doc)
    {
        long parameterId = -1;

        try
        {
            if (field.ParameterId is not null)
            {
                parameterId = field.ParameterId.Value;
            }
        }
        catch
        {
            // Non-parameter fields are keyed by name only.
        }

        return $"{parameterId}|{GetFieldName(field, doc)}";
    }

    private static void TryRenameSchedule(Document doc, ViewSchedule schedule, string baseName)
    {
        string uniqueName = MakeUniqueScheduleName(doc, baseName);

        try
        {
            schedule.Name = uniqueName;
        }
        catch
        {
            // The schedule already has a Revit-generated unique name; keeping it is
            // still valid output.
        }
    }

    private static string MakeUniqueScheduleName(Document doc, string baseName)
    {
        string candidateBase = SanitizeScheduleName(baseName);

        var existingNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (ViewSchedule schedule in new FilteredElementCollector(doc)
                     .OfClass(typeof(ViewSchedule))
                     .Cast<ViewSchedule>())
        {
            try
            {
                existingNames.Add(schedule.Name);
            }
            catch
            {
                // Schedules without a readable name are ignored for uniqueness.
            }
        }

        string candidate = candidateBase;
        int suffix = 1;

        while (existingNames.Contains(candidate))
        {
            suffix++;
            candidate = $"{candidateBase} ({suffix})";
        }

        return candidate;
    }

    private static string SanitizeScheduleName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return DefaultScheduleName;
        }

        var builder = new StringBuilder(name.Length);

        foreach (char character in name)
        {
            if (char.IsControl(character))
            {
                continue;
            }

            if (Array.IndexOf(ForbiddenNameChars, character) >= 0)
            {
                builder.Append(' ');
                continue;
            }

            builder.Append(character);
        }

        string cleaned = builder.ToString().Trim();
        if (cleaned.Length == 0)
        {
            return DefaultScheduleName;
        }

        return cleaned.Length > MaxScheduleNameLength
            ? cleaned[..MaxScheduleNameLength].TrimEnd()
            : cleaned;
    }
}
