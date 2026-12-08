using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using BoredpileRebarBuilder.Models;

namespace BoredpileRebarBuilder.Services;

/// <summary>
/// Manages JSON rebar configuration presets on disk.
/// </summary>
public sealed class PresetService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _presetsDirectory;

    public PresetService()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "BoredpileRebarBuilder",
            "presets"))
    {
    }

    public PresetService(string presetsDirectory)
    {
        if (string.IsNullOrWhiteSpace(presetsDirectory))
            throw new ArgumentException("Presets directory cannot be empty.", nameof(presetsDirectory));

        _presetsDirectory = presetsDirectory;
    }

    public string PresetsDirectory => _presetsDirectory;

    public void EnsureDefaultPreset()
    {
        Directory.CreateDirectory(_presetsDirectory);
        RebarConfig[] builtIns =
        {
            RebarConfig.CreateHbr2Dia1800Default(),
            RebarConfig.CreateHbr2Dia1800PdaDefault()
        };

        foreach (RebarConfig cfg in builtIns)
        {
            string path = GetPresetPath(cfg.PresetName);
            if (!File.Exists(path))
            {
                SavePreset(cfg);
            }
        }
    }

    public IReadOnlyList<string> ListPresetNames()
    {
        EnsureDefaultPreset();
        return Directory.GetFiles(_presetsDirectory, "*.json")
            .Select(f => Path.GetFileNameWithoutExtension(f))
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public RebarConfig LoadPreset(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Preset name cannot be empty.", nameof(name));

        string path = GetPresetPath(name);
        if (!File.Exists(path))
            throw new FileNotFoundException($"Preset '{name}' not found.", path);

        return ImportFromFile(path);
    }

    public void SavePreset(RebarConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        Directory.CreateDirectory(_presetsDirectory);

        string name = string.IsNullOrWhiteSpace(config.PresetName)
            ? "CustomPreset"
            : config.PresetName;

        string path = GetPresetPath(name);
        ExportToFile(config, path);
    }

    public void ExportToFile(RebarConfig config, string filePath)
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

    public RebarConfig ImportFromFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("File path cannot be empty.", nameof(filePath));

        string json = File.ReadAllText(filePath);
        var config = JsonSerializer.Deserialize<RebarConfig>(json, JsonOptions);
        if (config == null)
            throw new InvalidDataException($"Failed to deserialize RebarConfig from '{filePath}'.");

        return config;
    }

    private string GetPresetPath(string presetName)
    {
        string sanitized = presetName.Trim();
        foreach (char c in Path.GetInvalidFileNameChars())
        {
            sanitized = sanitized.Replace(c, '_');
        }
        return Path.Combine(_presetsDirectory, $"{sanitized}.json");
    }
}
