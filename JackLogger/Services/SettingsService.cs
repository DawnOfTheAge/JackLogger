using System.IO;
using System.Text.Json;
using JackLogger.Models;

namespace JackLogger.Services;

/// <summary>Loads and saves <see cref="AppSettings"/> to %APPDATA%\JackLogger\settings.json.</summary>
public sealed class SettingsService
{
    private static readonly string SettingsDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "JackLogger");

    private static readonly string SettingsPath =
        Path.Combine(SettingsDir, "settings.json");

    private static readonly JsonSerializerOptions _options = new() { WriteIndented = true };

    /// <summary>Loads settings from disk, returning factory defaults on any error.</summary>
    public AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, _options);
                if (settings is not null)
                {
                    // Ensure all level keys present (forward-compat)
                    EnsureDefaultLevelColors(settings);
                    return settings;
                }
            }
        }
        catch { /* fall through to defaults */ }
        return GetDefaults();
    }

    /// <summary>Persists <paramref name="settings"/> to disk.</summary>
    public void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(SettingsDir);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(settings, _options));
        }
        catch { /* silently ignore I/O errors */ }
    }

    /// <summary>Returns a fresh <see cref="AppSettings"/> with all factory defaults.</summary>
    public AppSettings GetDefaults() => new AppSettings();

    // -------------------------------------------------------------------------

    private static void EnsureDefaultLevelColors(AppSettings settings)
    {
        var defaults = new AppSettings().LevelColors;
        foreach (var kvp in defaults)
            settings.LevelColors.TryAdd(kvp.Key, kvp.Value);
    }
}
