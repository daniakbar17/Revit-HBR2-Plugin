using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using BoredpileRebarBuilder.PedestalLrb.Models;

namespace BoredpileRebarBuilder.PedestalLrb.Services;

/// <summary>
/// Manages JSON Pedestal LRB rebar configuration presets on disk.
/// </summary>
public sealed class PedestalLrbPresetService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _presetsDirectory;
    private readonly string? _fallbackDirectory;

    public PedestalLrbPresetService()
        : this(
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "BoredpileRebarBuilder",
                "presets-pedestal-lrb"),
            ResolveAssemblyPresetsDirectory())
    {
    }

    public PedestalLrbPresetService(string presetsDirectory)
        : this(presetsDirectory, ResolveAssemblyPresetsDirectory())
    {
    }

    public PedestalLrbPresetService(string presetsDirectory, string? fallbackDirectory)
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

        PedestalLrbRebarConfig defaultCfg = PedestalLrbRebarConfig.CreateHbr2P147SDefault();
        string targetPath = GetPresetPath(_presetsDirectory, defaultCfg.PresetName);
        if (File.Exists(targetPath))
            return;

        if (_fallbackDirectory != null)
        {
            string fallbackPath = GetPresetPath(_fallbackDirectory, defaultCfg.PresetName);
            if (File.Exists(fallbackPath))
            {
                PedestalLrbRebarConfig loaded = ImportFromFile(fallbackPath);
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

    public PedestalLrbRebarConfig LoadPreset(string name)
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

        throw new FileNotFoundException($"Pedestal LRB preset '{name}' not found.", path);
    }

    public void SavePreset(PedestalLrbRebarConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        Directory.CreateDirectory(_presetsDirectory);

        string name = string.IsNullOrWhiteSpace(config.PresetName)
            ? "CustomPedestalLrbPreset"
            : config.PresetName;

        string path = GetPresetPath(_presetsDirectory, name);
        ExportToFile(config, path);
    }

    public void ExportToFile(PedestalLrbRebarConfig config, string filePath)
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

    public PedestalLrbRebarConfig ImportFromFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("File path cannot be empty.", nameof(filePath));

        string json = File.ReadAllText(filePath);
        return JsonSerializer.Deserialize<PedestalLrbRebarConfig>(json, JsonOptions)
            ?? throw new InvalidDataException($"Gagal membaca preset JSON dari '{filePath}'.");
    }

    private static string GetPresetPath(string dir, string name)
    {
        string safe = string.Concat(name.Split(Path.GetInvalidFileNameChars())).Trim();
        if (string.IsNullOrEmpty(safe))
            safe = "CustomPedestalLrbPreset";
        return Path.Combine(dir, safe + ".json");
    }

    private static string? ResolveAssemblyPresetsDirectory()
    {
        string? asmDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        if (string.IsNullOrEmpty(asmDir))
            return null;
        string candidate = Path.Combine(asmDir, "presets");
        return Directory.Exists(candidate) ? candidate : null;
    }
}
