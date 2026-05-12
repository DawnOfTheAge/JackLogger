using System.Windows.Media;
using JackLoggerClient;
using WpfColor = System.Windows.Media.Color;

namespace JackLogger.Services;

/// <summary>
/// Static registry of per-severity colors used by WPF value converters.
/// Call <see cref="UpdateColors"/> after loading or changing settings.
/// </summary>
public static class LevelColorService
{
    private static readonly Dictionary<LogLevel, WpfColor> _colors = new()
    {
        [LogLevel.Trace]       = (WpfColor)ColorConverter.ConvertFromString("#808080"),
        [LogLevel.Debug]       = (WpfColor)ColorConverter.ConvertFromString("#0078D4"),
        [LogLevel.Information] = (WpfColor)ColorConverter.ConvertFromString("#107C10"),
        [LogLevel.Warning]     = (WpfColor)ColorConverter.ConvertFromString("#FFA500"),
        [LogLevel.Error]       = (WpfColor)ColorConverter.ConvertFromString("#D83B01"),
        [LogLevel.Critical]    = (WpfColor)ColorConverter.ConvertFromString("#8B0000"),
    };

    /// <summary>
    /// Raised whenever level colors or the active theme change.
    /// Subscribe to trigger redraws in appearance-sensitive controls.
    /// </summary>
    public static event Action? AppearanceChanged;

    /// <summary>Updates the color map from a settings dictionary (LogLevel name → hex string).</summary>
    public static void UpdateColors(Dictionary<string, string> levelColors)
    {
        foreach (var kvp in levelColors)
        {
            if (Enum.TryParse<LogLevel>(kvp.Key, out var level))
            {
                try { _colors[level] = (WpfColor)ColorConverter.ConvertFromString(kvp.Value); }
                catch { /* keep existing color on bad hex */ }
            }
        }
        AppearanceChanged?.Invoke();
    }

    /// <summary>Notifies subscribers that the UI theme has changed.</summary>
    public static void NotifyThemeChanged() => AppearanceChanged?.Invoke();

    /// <summary>Returns the configured <see cref="WpfColor"/> for <paramref name="level"/>.</summary>
    public static WpfColor GetColor(LogLevel level) =>
        _colors.TryGetValue(level, out var c) ? c : Colors.Transparent;

    /// <summary>Returns the configured color as a solid <see cref="SolidColorBrush"/>.</summary>
    public static SolidColorBrush GetBrush(LogLevel level) =>
        new SolidColorBrush(GetColor(level));

    /// <summary>Returns a semi-transparent tint brush suitable for row backgrounds.</summary>
    public static SolidColorBrush GetRowTintBrush(LogLevel level)
    {
        var c = GetColor(level);
        return new SolidColorBrush(WpfColor.FromArgb(38, c.R, c.G, c.B)); // ~15% opacity
    }
}
