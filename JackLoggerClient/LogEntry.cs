namespace JackLoggerClient;

/// <summary>Represents a single log entry transmitted over TCP as a JSON line.</summary>
public record LogEntry
{
    /// <summary>The severity level of this log entry.</summary>
    public LogLevel Severity { get; init; }

    /// <summary>UTC timestamp formatted as "yyyy-MM-dd HH:mm:ss.fff".</summary>
    public string Timestamp { get; init; } = string.Empty;

    /// <summary>Source file name (without path) that produced the log entry.</summary>
    public string Source { get; init; } = string.Empty;

    /// <summary>Name of the calling method.</summary>
    public string Method { get; init; } = string.Empty;

    /// <summary>Line number in the source file.</summary>
    public int Line { get; init; }

    /// <summary>Human-readable log message.</summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>Optional tags associated with this entry.</summary>
    public string[] Tags { get; init; } = Array.Empty<string>();
}
