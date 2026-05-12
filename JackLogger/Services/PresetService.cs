using System.IO;
using System.Text.Json;
using JackLogger.Models;

namespace JackLogger.Services;

/// <summary>Loads and saves filter presets to %APPDATA%\JackLogger\presets.json.</summary>
public sealed class PresetService
{
    private static readonly string PresetsPath =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                     "JackLogger", "presets.json");

    private static readonly JsonSerializerOptions _options = new() { WriteIndented = true };

    /// <summary>Loads all saved presets from disk, returning an empty list on any error.</summary>
    public List<FilterPreset> Load()
    {
        try
        {
            if (File.Exists(PresetsPath))
            {
                var json = File.ReadAllText(PresetsPath);
                var list = JsonSerializer.Deserialize<List<FilterPreset>>(json, _options);
                if (list is not null) return list;
            }
        }
        catch { /* fall through */ }
        return new List<FilterPreset>();
    }

    /// <summary>Persists the given presets to disk.</summary>
    public void Save(IEnumerable<FilterPreset> presets)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PresetsPath)!);
            File.WriteAllText(PresetsPath, JsonSerializer.Serialize(presets.ToList(), _options));
        }
        catch { /* silently ignore I/O errors */ }
    }
}
