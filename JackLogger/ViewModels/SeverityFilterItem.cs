using JackLogger.Helpers;
using JackLoggerClient;

namespace JackLogger.ViewModels;

/// <summary>Represents a single severity level in the filter dropdown, with a checked state.</summary>
public sealed class SeverityFilterItem : ObservableObject
{
    private bool _isChecked = true;

    /// <summary>The log level this item represents.</summary>
    public LogLevel Level { get; }

    /// <summary>Display name for this level.</summary>
    public string Name => Level.ToString();

    /// <summary>Whether entries at this level pass through the filter.</summary>
    public bool IsChecked
    {
        get => _isChecked;
        set => SetProperty(ref _isChecked, value);
    }

    /// <summary>Initialises a new filter item for the given <paramref name="level"/>.</summary>
    public SeverityFilterItem(LogLevel level) => Level = level;
}
