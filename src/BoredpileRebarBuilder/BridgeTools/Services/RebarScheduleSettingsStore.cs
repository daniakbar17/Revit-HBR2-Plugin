using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using BoredpileRebarBuilder.BridgeTools.Models;

namespace BoredpileRebarBuilder.BridgeTools.Services;

/// <summary>
/// Persists <see cref="RebarScheduleOptions"/> to
/// <c>%APPDATA%\BridgeRebarAutoTag\schedule_settings.json</c>.
/// </summary>
public static class RebarScheduleSettingsStore
{
    private const string AppFolderName = "BridgeRebarAutoTag";
    private const string FileName = "schedule_settings.json";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string SettingsDirectory =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            AppFolderName);

    public static string SettingsPath => Path.Combine(SettingsDirectory, FileName);

    /// <summary>
    /// Loads saved options. Returns fresh defaults when the file is missing,
    /// empty, or cannot be parsed.
    /// </summary>
    public static RebarScheduleOptions Load() => LoadFrom(SettingsPath);

    /// <summary>
    /// Loads options from an explicit file. Same fallback rules as <see cref="Load"/>,
    /// and missing or unknown columns are repaired against
    /// <see cref="RebarScheduleOptions.CreateDefaultColumns"/>.
    /// </summary>
    public static RebarScheduleOptions LoadFrom(string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return new RebarScheduleOptions();
            }

            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
            {
                return new RebarScheduleOptions();
            }

            RebarScheduleOptions? options =
                JsonSerializer.Deserialize<RebarScheduleOptions>(json, SerializerOptions);

            if (options is null)
            {
                return new RebarScheduleOptions();
            }

            if (options.ColumnsSchemaVersion < RebarScheduleOptions.CurrentColumnsSchemaVersion)
            {
                // Saved settings predate the current default table layout: reset the
                // columns once so users automatically pick up the new BBS table.
                options.Columns = RebarScheduleOptions.CreateDefaultColumns();
                options.ColumnsSchemaVersion = RebarScheduleOptions.CurrentColumnsSchemaVersion;
            }

            NormalizeColumns(options);
            NormalizeRules(options);
            return options;
        }
        catch
        {
            return new RebarScheduleOptions();
        }
    }

    /// <summary>
    /// Writes options as indented JSON, creating the settings directory when needed.
    /// </summary>
    public static void Save(RebarScheduleOptions options) => SaveTo(SettingsPath, options);

    /// <summary>
    /// Writes options to an explicit file, creating its directory when needed.
    /// </summary>
    public static void SaveTo(string path, RebarScheduleOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        NormalizeColumns(options);
        NormalizeRules(options);

        string? directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string json = JsonSerializer.Serialize(options, SerializerOptions);
        File.WriteAllText(path, json);
    }

    /// <summary>
    /// Guarantees a complete, duplicate-free and contiguously ordered column list:
    /// missing enum values are appended and the saved display order is preserved.
    /// </summary>
    private static void NormalizeColumns(RebarScheduleOptions options)
    {
        List<RebarScheduleColumnConfig> defaults =
            RebarScheduleOptions.CreateDefaultColumns();

        if (options.Columns is null || options.Columns.Count == 0)
        {
            options.Columns = defaults;
            return;
        }

        var seen = new HashSet<RebarScheduleColumnKey>();
        var restored = new List<RebarScheduleColumnConfig>(options.Columns.Count);

        foreach (RebarScheduleColumnConfig? column in options.Columns)
        {
            if (column is null || !seen.Add(column.Key))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(column.Header))
            {
                column.Header = FindDefault(defaults, column.Key)?.Header ?? column.Key.ToString();
            }

            if (column.WidthMm <= 0.0)
            {
                column.WidthMm = FindDefault(defaults, column.Key)?.WidthMm ?? 25.0;
            }

            restored.Add(column);
        }

        foreach (RebarScheduleColumnConfig fallback in defaults)
        {
            if (seen.Add(fallback.Key))
            {
                restored.Add(new RebarScheduleColumnConfig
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

        // Keep the user's saved display order, then renumber contiguously.
        restored.Sort(static (left, right) =>
        {
            int result = left.Order.CompareTo(right.Order);
            return result != 0 ? result : left.Key.CompareTo(right.Key);
        });

        for (int i = 0; i < restored.Count; i++)
        {
            restored[i].Order = i;
        }

        options.Columns = restored;
    }

    /// <summary>
    /// Guarantees non-null filter / sort rule lists so both survive a JSON
    /// round-trip (<c>"Filters": null</c> or a missing property also yield lists).
    /// </summary>
    private static void NormalizeRules(RebarScheduleOptions options)
    {
        options.Filters ??= [];
        options.Filters.RemoveAll(static rule => rule is null);

        foreach (ScheduleFilterRule? rule in options.Filters)
        {
            if (rule is not null)
            {
                rule.Value ??= string.Empty;
            }
        }

        options.SortRules ??= RebarScheduleOptions.CreateDefaultSortRules();
        options.SortRules.RemoveAll(static rule => rule is null);
    }

    private static RebarScheduleColumnConfig? FindDefault(
        List<RebarScheduleColumnConfig> defaults,
        RebarScheduleColumnKey key)
    {
        foreach (RebarScheduleColumnConfig column in defaults)
        {
            if (column.Key == key)
            {
                return column;
            }
        }

        return null;
    }
}
