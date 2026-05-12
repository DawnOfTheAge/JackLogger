using System.Windows;
using JackLogger.Models;
using JackLogger.Services;

namespace JackLogger;

/// <summary>Application entry point; wires up shared services and applies initial settings.</summary>
public partial class App : Application
{
    /// <summary>Shared settings service (singleton for the process lifetime).</summary>
    public static SettingsService SettingsService { get; private set; } = null!;

    /// <summary>Shared filter preset service.</summary>
    public static PresetService PresetService { get; private set; } = null!;

    /// <summary>Shared file logger service.</summary>
    public static FileLoggerService FileLoggerService { get; private set; } = null!;

    /// <summary>Shared TCP listener service.</summary>
    public static TcpListenerService TcpListenerService { get; private set; } = null!;

    /// <summary>Currently loaded application settings.</summary>
    public static AppSettings Settings { get; set; } = null!;

    /// <summary>Shared monitoring service (rule-based alerting + anomaly detection).</summary>
    public static MonitoringService MonitoringService { get; private set; } = null!;

    /// <inheritdoc/>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        SettingsService    = new SettingsService();
        PresetService      = new PresetService();
        Settings           = SettingsService.Load();
        TcpListenerService = new TcpListenerService(Settings.ListenerPort);
        FileLoggerService  = new FileLoggerService(DateTime.Now);
        MonitoringService  = new MonitoringService();

        if (Settings.LogToFile)
            FileLoggerService.Enable();

        // Apply persisted theme and level colors
        ApplyTheme(Settings.Theme);
        LevelColorService.UpdateColors(Settings.LevelColors);

        MonitoringService.Start();
    }

    /// <inheritdoc/>
    protected override void OnExit(ExitEventArgs e)
    {
        MonitoringService.Dispose();
        TcpListenerService.Dispose();
        FileLoggerService.Dispose();
        base.OnExit(e);
    }

    /// <summary>Enables or disables file logging and persists the setting.</summary>
    public static void ApplyLogToFile(bool enabled)
    {
        if (enabled) FileLoggerService.Enable();
        else         FileLoggerService.Disable();
    }

    /// <summary>
    /// Swaps the active theme resource dictionary.
    /// Resolves "System" to Light or Dark based on the Windows registry.
    /// </summary>
    public static void ApplyTheme(string theme)
    {
        var resolved = theme switch
        {
            "Light"  => "Light",
            "Dark"   => "Dark",
            "System" => IsWindowsDarkMode() ? "Dark" : "Light",
            _        => "Light"
        };

        var uri = new Uri($"/Themes/{resolved}.xaml", UriKind.Relative);
        var dicts = Application.Current.Resources.MergedDictionaries;

        var existing = dicts.FirstOrDefault(d =>
            d.Source?.ToString().Contains("/Themes/") == true);

        var newDict = new ResourceDictionary { Source = uri };

        if (existing is not null)
        {
            var idx = dicts.IndexOf(existing);
            dicts.Remove(existing);
            dicts.Insert(idx, newDict);
        }
        else
        {
            dicts.Add(newDict);
        }

        LevelColorService.NotifyThemeChanged();
    }

    // -------------------------------------------------------------------------

    private static bool IsWindowsDarkMode()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int i && i == 0;
        }
        catch { return false; }
    }
}
