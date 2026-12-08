using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using BoredpileRebarBuilder.Pilecap.Models;

namespace BoredpileRebarBuilder.Pilecap.Services;

/// <summary>
/// Manages JSON pilecap rebar configuration presets on disk.
/// </summary>
public sealed class PilecapPresetService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _presetsDirectory;
    private readonly string? _fallbackDirectory;

    public PilecapPresetService()
        : this(
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "BoredpileRebarBuilder",
                "presets-pilecap"),
            ResolveAssemblyPresetsDirectory())
    {
    }

    public PilecapPresetService(string presetsDirectory)
        : this(presetsDirectory, ResolveAssemblyPresetsDirectory())
    {
    }

    public PilecapPresetService(string presetsDirectory, string? fallbackDirectory)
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

        PilecapRebarConfig defaultCfg = PilecapRebarConfig.CreateHbr2P147SDefault();
        string targetPath = GetPresetPath(_presetsDirectory, defaultCfg.PresetName);
        if (File.Exists(targetPath))
            return;

        if (_fallbackDirectory != null)
        {
            string fallbackPath = GetPresetPath(_fallbackDirectory, defaultCfg.PresetName);
            if (File.Exists(fallbackPath))
            {
                PilecapRebarConfig loaded = ImportFromFile(fallbackPath);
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

    public PilecapRebarConfig LoadPreset(string name)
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

        throw new FileNotFoundException($"Pilecap preset '{name}' not found.", path);
    }

    public void SavePreset(PilecapRebarConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        Directory.CreateDirectory(_presetsDirectory);

        string name = string.IsNullOrWhiteSpace(config.PresetName)
            ? "CustomPilecapPreset"
            : config.PresetName;

        string path = GetPresetPath(_presetsDirectory, name);
        ExportToFile(config, path);
    }

    public void ExportToFile(PilecapRebarConfig config, string filePath)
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

    public PilecapRebarConfig ImportFromFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("File path cannot be empty.", nameof(filePath));

        string json = File.ReadAllText(filePath);
        PilecapRebarConfig? config = JsonSerializer.Deserialize<PilecapRebarConfig>(json, JsonOptions);
        if (config == null)
            throw new InvalidDataException($"Failed to deserialize PilecapRebarConfig from '{filePath}'.");

        return config;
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
