using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using BoredpileRebarBuilder.Pierhead.Models;

namespace BoredpileRebarBuilder.Pierhead.Services;

/// <summary>
/// Single row in a pierhead batch manifest CSV (for 400+ pier batch runs).
/// </summary>
public sealed record PierheadBatchEntry(string PierName, string PresetName, long? HostElementId);

/// <summary>
/// Manages JSON pierhead rebar configuration presets and batch CSV manifests on disk.
/// </summary>
public sealed class PierheadPresetService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _presetsDirectory;
    private readonly string? _fallbackDirectory;

    public PierheadPresetService()
        : this(
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "BoredpileRebarBuilder",
                "presets-pierhead"),
            ResolveAssemblyPresetsDirectory())
    {
    }

    public PierheadPresetService(string presetsDirectory)
        : this(presetsDirectory, ResolveAssemblyPresetsDirectory())
    {
    }

    public PierheadPresetService(string presetsDirectory, string? fallbackDirectory)
    {
        if (string.IsNullOrWhiteSpace(presetsDirectory))
            throw new ArgumentException("Presets directory cannot be empty.", nameof(presetsDirectory));

        _presetsDirectory = presetsDirectory;
        _fallbackDirectory = string.IsNullOrWhiteSpace(fallbackDirectory) ? null : fallbackDirectory;
    }

    public string PresetsDirectory => _presetsDirectory;

    public void EnsureDefaultPreset()
    {
        Directory.CreateDirectory(_presetsDirectory);

        PierheadRebarConfig defaultCfg = PierheadRebarConfig.CreateHbr2P147SDefault();
        string targetPath = GetPresetPath(_presetsDirectory, defaultCfg.PresetName);
        if (File.Exists(targetPath))
            return;

        if (_fallbackDirectory != null)
        {
            string fallbackPath = GetPresetPath(_fallbackDirectory, defaultCfg.PresetName);
            if (File.Exists(fallbackPath))
            {
                PierheadRebarConfig loaded = ImportFromFile(fallbackPath);
                ExportToFile(loaded, targetPath);
                return;
            }
        }

        SavePreset(defaultCfg);
    }

    public IReadOnlyList<string> ListPresetNames()
    {
        EnsureDefaultPreset();
        return Directory.GetFiles(_presetsDirectory, "*.json")
            .Select(f => Path.GetFileNameWithoutExtension(f))
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public PierheadRebarConfig LoadPreset(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Preset name cannot be empty.", nameof(name));

        string path = GetPresetPath(_presetsDirectory, name);
        if (File.Exists(path))
            return ImportFromFile(path);

        if (_fallbackDirectory != null)
        {
            string fallbackPath = GetPresetPath(_fallbackDirectory, name);
            if (File.Exists(fallbackPath))
                return ImportFromFile(fallbackPath);
        }

        throw new FileNotFoundException($"Pierhead preset '{name}' not found.", path);
    }

    public void SavePreset(PierheadRebarConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        Directory.CreateDirectory(_presetsDirectory);

        string name = string.IsNullOrWhiteSpace(config.PresetName)
            ? "CustomPierheadPreset"
            : config.PresetName;

        string path = GetPresetPath(_presetsDirectory, name);
        ExportToFile(config, path);
    }

    public void ExportToFile(PierheadRebarConfig config, string filePath)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("File path cannot be empty.", nameof(filePath));

        string? dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        string json = JsonSerializer.Serialize(config, JsonOptions);
        File.WriteAllText(filePath, json);
    }

    public PierheadRebarConfig ImportFromFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("File path cannot be empty.", nameof(filePath));

        string json = File.ReadAllText(filePath);
        PierheadRebarConfig? config = JsonSerializer.Deserialize<PierheadRebarConfig>(json, JsonOptions);
        if (config == null)
            throw new InvalidDataException($"Failed to deserialize PierheadRebarConfig from '{filePath}'.");

        return config;
    }

    /// <summary>
    /// Loads a batch manifest CSV (PierName,PresetName,HostElementId) for 400+ pierhead batch runs.
    /// </summary>
    public static List<PierheadBatchEntry> LoadBatchCsv(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("CSV path cannot be empty.", nameof(path));
        if (!File.Exists(path))
            throw new FileNotFoundException($"Batch CSV manifest not found: '{path}'.", path);

        var entries = new List<PierheadBatchEntry>();
        string[] lines = File.ReadAllLines(path, Encoding.UTF8);

        for (int i = 0; i < lines.Length; i++)
        {
            string raw = lines[i].Trim();
            if (string.IsNullOrEmpty(raw) || raw.StartsWith('#'))
                continue;

            string[] parts = raw.Split(',');
            string col0 = parts[0].Trim().Trim('"');
            string col1 = parts.Length > 1 ? parts[1].Trim().Trim('"') : string.Empty;
            string col2 = parts.Length > 2 ? parts[2].Trim().Trim('"') : string.Empty;

            if (i == 0 && (col0.Equals("PierName", StringComparison.OrdinalIgnoreCase)
                        || col0.Equals("PierTag", StringComparison.OrdinalIgnoreCase)
                        || col0.Equals("HostName", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(col0))
                continue;

            string presetName = string.IsNullOrWhiteSpace(col1) ? "HBR2-Pierhead-P147S" : col1;
            long? hostId = null;
            if (!string.IsNullOrWhiteSpace(col2) && long.TryParse(col2, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsedId))
                hostId = parsedId;

            entries.Add(new PierheadBatchEntry(col0, presetName, hostId));
        }

        return entries;
    }

    /// <summary>
    /// Writes a sample batch manifest CSV template for multi-pier runs.
    /// </summary>
    public static void WriteSampleBatchCsv(string path, int count = 10)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("CSV path cannot be empty.", nameof(path));

        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var sb = new StringBuilder();
        sb.AppendLine("PierName,PresetName,HostElementId");
        for (int i = 1; i <= Math.Max(1, count); i++)
        {
            sb.AppendLine($"P{140 + i}S,HBR2-Pierhead-P147S,");
        }

        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
    }

    private static string GetPresetPath(string directory, string presetName)
    {
        string sanitized = presetName.Trim();
        foreach (char c in Path.GetInvalidFileNameChars())
        {
            sanitized = sanitized.Replace(c, '_');
        }
        return Path.Combine(directory, $"{sanitized}.json");
    }

    private static string? ResolveAssemblyPresetsDirectory()
    {
        string? assemblyDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        string baseDir = !string.IsNullOrWhiteSpace(assemblyDir)
            ? assemblyDir
            : AppContext.BaseDirectory;

        string direct = Path.Combine(baseDir, "presets");
        if (Directory.Exists(direct))
            return direct;

        var dir = new DirectoryInfo(baseDir);
        for (int i = 0; i < 6 && dir != null; i++)
        {
            string candidate = Path.Combine(dir.FullName, "presets");
            if (Directory.Exists(candidate))
                return candidate;
            dir = dir.Parent;
        }

        return null;
    }
}
