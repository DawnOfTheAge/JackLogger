using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Media;
using JackLogger.Helpers;
using JackLogger.Models;
using JackLogger.Services;
using JackLoggerClient;

namespace JackLogger.ViewModels;

/// <summary>View-model for a single level-color swatch row in Settings.</summary>
public sealed class LevelColorItem : ObservableObject
{
    private string _hexColor;

    /// <summary>The log level this item represents.</summary>
    public LogLevel Level { get; }

    /// <summary>Display name for this level.</summary>
    public string Name => Level.ToString();

    /// <summary>Hex color string (e.g. "#FF0000").</summary>
    public string HexColor
    {
        get => _hexColor;
        set
        {
            if (SetProperty(ref _hexColor, value))
                OnPropertyChanged(nameof(ColorBrush));
        }
    }

    /// <summary>Brush derived from <see cref="HexColor"/> for the swatch button.</summary>
    public SolidColorBrush ColorBrush
    {
        get
        {
            try { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(_hexColor)); }
            catch { return new SolidColorBrush(Colors.Gray); }
        }
    }

    /// <summary>Command that opens the color picker for this level.</summary>
    public RelayCommand PickColorCommand { get; }

    /// <summary>Initialises with the given level and hex color, and a pick-color callback.</summary>
    public LevelColorItem(LogLevel level, string hexColor, Action<LevelColorItem> pickAction)
    {
        Level        = level;
        _hexColor    = hexColor;
        PickColorCommand = new RelayCommand(() => pickAction(this));
    }
}

/// <summary>View-model for <c>SettingsWindow</c>.</summary>
public sealed class SettingsViewModel : ObservableObject
{
    private readonly SettingsService    _settingsService;
    private readonly TcpListenerService _tcpService;
    private readonly Action<string>     _applyTheme;
    private readonly Action<bool>       _applyLogToFile;

    private int    _listenerPort;
    private string _theme = "System";
    private string _portValidationError = string.Empty;
    private bool   _logToFile;

    // ── constructor ───────────────────────────────────────────────────────────

    /// <summary>Initialises the settings view-model from current persisted settings.</summary>
    public SettingsViewModel(
        SettingsService    settingsService,
        TcpListenerService tcpService,
        Action<string>     applyTheme,
        Action<bool>       applyLogToFile)
    {
        _settingsService = settingsService;
        _tcpService      = tcpService;
        _applyTheme      = applyTheme;
        _applyLogToFile  = applyLogToFile;

        var settings = _settingsService.Load();
        LoadFromSettings(settings);

        ApplyPortCommand   = new RelayCommand(ExecuteApplyPort,  () => string.IsNullOrEmpty(PortValidationError));
        ResetColorsCommand = new RelayCommand(ExecuteResetColors);
        ResetAllCommand    = new RelayCommand(ExecuteResetAll);
        SaveCommand        = new RelayCommand(ExecuteSave);
    }

    // ── properties ────────────────────────────────────────────────────────────

    /// <summary>TCP listener port (1024–65535).</summary>
    public int ListenerPort
    {
        get => _listenerPort;
        set
        {
            if (SetProperty(ref _listenerPort, value))
            {
                PortValidationError = (value < 1024 || value > 65535)
                    ? "Port must be between 1024 and 65535."
                    : string.Empty;
            }
        }
    }

    /// <summary>Validation message shown when the port value is out of range.</summary>
    public string PortValidationError
    {
        get => _portValidationError;
        private set => SetProperty(ref _portValidationError, value);
    }

    /// <summary>Selected theme name: Light, Dark, or System.</summary>
    public string Theme
    {
        get => _theme;
        set
        {
            if (SetProperty(ref _theme, value))
            {
                OnPropertyChanged(nameof(IsLightTheme));
                OnPropertyChanged(nameof(IsDarkTheme));
                OnPropertyChanged(nameof(IsSystemTheme));
                _applyTheme(value);
            }
        }
    }

    /// <summary>Bound to Light radio button.</summary>
    public bool IsLightTheme
    {
        get => Theme == "Light";
        set { if (value) Theme = "Light"; }
    }

    /// <summary>Bound to Dark radio button.</summary>
    public bool IsDarkTheme
    {
        get => Theme == "Dark";
        set { if (value) Theme = "Dark"; }
    }

    /// <summary>Bound to System radio button.</summary>
    public bool IsSystemTheme
    {
        get => Theme == "System";
        set { if (value) Theme = "System"; }
    }

    /// <summary>Whether received log entries should also be written to a file.</summary>
    public bool LogToFile
    {
        get => _logToFile;
        set => SetProperty(ref _logToFile, value);
    }

    /// <summary>Collection of per-level color items shown in the settings UI.</summary>
    public ObservableCollection<LevelColorItem> LevelColorItems { get; } = new();

    // ── commands ──────────────────────────────────────────────────────────────

    /// <summary>Restarts the TCP listener on the configured port.</summary>
    public RelayCommand ApplyPortCommand { get; }

    /// <summary>Resets all level colors to factory defaults.</summary>
    public RelayCommand ResetColorsCommand { get; }

    /// <summary>Resets all settings to factory defaults.</summary>
    public RelayCommand ResetAllCommand { get; }

    /// <summary>Persists current settings to disk.</summary>
    public RelayCommand SaveCommand { get; }

    // ── public helpers ────────────────────────────────────────────────────────

    /// <summary>Builds an <see cref="AppSettings"/> from the current view-model state.</summary>
    public AppSettings ToSettings() => new AppSettings
    {
        ListenerPort = _listenerPort,
        Theme        = _theme,
        LogToFile    = _logToFile,
        LevelColors  = LevelColorItems.ToDictionary(i => i.Name, i => i.HexColor)
    };

    // ── private helpers ───────────────────────────────────────────────────────

    private void LoadFromSettings(AppSettings settings)
    {
        _listenerPort = settings.ListenerPort;
        _theme        = settings.Theme;
        _logToFile    = settings.LogToFile;

        LevelColorItems.Clear();
        foreach (var level in Enum.GetValues<LogLevel>())
        {
            settings.LevelColors.TryGetValue(level.ToString(), out var hex);
            hex ??= "#808080";
            LevelColorItems.Add(new LevelColorItem(level, hex, PickColorForItem));
        }
    }

    private void PickColorForItem(LevelColorItem item)
    {
        // Open Windows Forms ColorDialog via interop
        using var dlg = new System.Windows.Forms.ColorDialog
        {
            FullOpen     = true,
            AnyColor     = true,
            CustomColors = Array.Empty<int>()
        };

        try
        {
            var initial = (Color)ColorConverter.ConvertFromString(item.HexColor);
            dlg.Color = System.Drawing.Color.FromArgb(initial.R, initial.G, initial.B);
        }
        catch { }

        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            var c = dlg.Color;
            item.HexColor = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
        }
    }

    private async void ExecuteApplyPort()
    {
        ExecuteSave();
        await _tcpService.StartAsync(_listenerPort);
    }

    private void ExecuteResetColors()
    {
        var defaults = new AppSettings().LevelColors;
        foreach (var item in LevelColorItems)
        {
            if (defaults.TryGetValue(item.Name, out var hex))
                item.HexColor = hex;
        }
    }

    private void ExecuteResetAll()
    {
        var result = MessageBox.Show(
            "Reset all settings to factory defaults?", "Confirm Reset",
            MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes) return;

        var defaults = _settingsService.GetDefaults();
        _settingsService.Save(defaults);
        LoadFromSettings(defaults);
        _applyTheme(defaults.Theme);
        _applyLogToFile(defaults.LogToFile);
        OnPropertyChanged(nameof(ListenerPort));
        OnPropertyChanged(nameof(Theme));
        OnPropertyChanged(nameof(LogToFile));
    }

    private void ExecuteSave()
    {
        var settings = ToSettings();
        _settingsService.Save(settings);
        LevelColorService.UpdateColors(settings.LevelColors);
        _applyLogToFile(settings.LogToFile);
    }
}
