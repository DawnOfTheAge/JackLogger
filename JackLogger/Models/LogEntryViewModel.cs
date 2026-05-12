using System.Globalization;
using JackLoggerClient;

namespace JackLogger.Models;

/// <summary>
/// View-model wrapper around a <see cref="LogEntry"/> that exposes display-ready
/// properties for the DataGrid and detail panel.
/// </summary>
public sealed class LogEntryViewModel
{
    private static int _nextId;

    /// <summary>Auto-incrementing message ID assigned on arrival order.</summary>
    public int Id { get; } = Interlocked.Increment(ref _nextId);

    /// <summary>Resets the ID counter to zero (call when the log is cleared).</summary>
    public static void ResetId() => Interlocked.Exchange(ref _nextId, 0);

    /// <summary>The underlying immutable log entry.</summary>
    public LogEntry Entry { get; }

    /// <summary>Severity level of the entry.</summary>
    public LogLevel Severity => Entry.Severity;

    /// <summary>
    /// Timestamp in local time as a typed <see cref="DateTime"/>.
    /// <see cref="DateTime.MinValue"/> when the source string is unparseable.
    /// </summary>
    public DateTime LocalTimestamp { get; }

    /// <summary>Timestamp converted from UTC to local time for display.</summary>
    public string Timestamp { get; }

    /// <summary>Source file name.</summary>
    public string Source => Entry.Source;

    /// <summary>Calling method name.</summary>
    public string Method => Entry.Method;

    /// <summary>Source line number.</summary>
    public int Line => Entry.Line;

    /// <summary>Log message.</summary>
    public string Message => Entry.Message;

    /// <summary>Tags joined with ", " for display in the DataGrid.</summary>
    public string Tags => string.Join(", ", Entry.Tags);

    /// <summary>Initialises the view-model from a raw <see cref="LogEntry"/>.</summary>
    public LogEntryViewModel(LogEntry entry)
    {
        Entry = entry;
        if (DateTime.TryParseExact(entry.Timestamp,
                new[] { "yyyy-MM-dd HH:mm:ss.fff", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd" },
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var utc))
        {
            LocalTimestamp = utc.ToLocalTime();
            Timestamp      = LocalTimestamp.ToString("yyyy-MM-dd HH:mm:ss.fff");
        }
        else
        {
            LocalTimestamp = DateTime.MinValue;
            Timestamp      = entry.Timestamp; // already local or unrecognised format
        }
    }

    // ── helpers ──────────────────────────────────────────────────────────────
}
