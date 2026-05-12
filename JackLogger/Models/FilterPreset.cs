namespace JackLogger.Models;

/// <summary>A named snapshot of the current filter state that can be saved and reapplied.</summary>
public sealed class FilterPreset
{
    /// <summary>Display name of the preset.</summary>
    public string Name { get; set; } = string.Empty;

    public DateTime? FilterFrom   { get; set; }
    public DateTime? FilterTo     { get; set; }
    public string    FilterSource { get; set; } = string.Empty;
    public string    FilterMethod { get; set; } = string.Empty;
    public string    FilterSearch { get; set; } = string.Empty;
    public string    FilterTags   { get; set; } = string.Empty;

    /// <summary>Names of <see cref="JackLoggerClient.LogLevel"/> values that are enabled.</summary>
    public List<string> EnabledSeverities { get; set; } = new();
}
