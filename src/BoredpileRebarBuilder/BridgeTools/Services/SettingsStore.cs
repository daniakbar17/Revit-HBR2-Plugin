using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using BoredpileRebarBuilder.BridgeTools.Models;

namespace BoredpileRebarBuilder.BridgeTools.Services;

/// <summary>
/// Persists <see cref="TaggingOptions"/> to
/// <c>%APPDATA%\BridgeRebarAutoTag\settings.json</c>.
/// </summary>
public static class SettingsStore
{
    private const string AppFolderName = "BridgeRebarAutoTag";
    private const string FileName = "settings.json";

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
    public static TaggingOptions Load() => LoadFrom(SettingsPath);

    /// <summary>
    /// Loads options from an explicit file. Same fallback rules as <see cref="Load"/>.
    /// </summary>
    public static TaggingOptions LoadFrom(string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return new TaggingOptions();
            }

            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
            {
                return new TaggingOptions();
            }

            return JsonSerializer.Deserialize<TaggingOptions>(json, SerializerOptions)
                   ?? new TaggingOptions();
        }
        catch
        {
            return new TaggingOptions();
        }
    }

    /// <summary>
    /// Writes options as indented JSON, creating the settings directory when needed.
    /// </summary>
    public static void Save(TaggingOptions options) => SaveTo(SettingsPath, options);

    /// <summary>
    /// Writes options to an explicit file, creating its directory when needed.
    /// </summary>
    public static void SaveTo(string path, TaggingOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        string? directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string json = JsonSerializer.Serialize(options, SerializerOptions);
        File.WriteAllText(path, json);
    }
}
