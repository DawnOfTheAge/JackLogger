using System.IO;
using System.Text;
using JackLoggerClient;

namespace JackLogger.Services;

/// <summary>
/// Writes received log entries to a timestamped text file under a <c>Logs\</c>
/// sub-directory of the application's running directory.
/// The file is created on the first call to <see cref="Enable"/> and reused for
/// the lifetime of the application session (the startup timestamp is fixed).
/// All writes are thread-safe.
/// </summary>
public sealed class FileLoggerService : IDisposable
{
    private readonly DateTime _startupTime;
    private StreamWriter? _writer;
    private readonly object _lock = new();
    private bool _disposed;

    /// <param name="startupTime">
    /// The application startup time used to name the log file.
    /// </param>
    public FileLoggerService(DateTime startupTime) => _startupTime = startupTime;

    /// <summary>Whether file logging is currently active.</summary>
    public bool IsEnabled { get; private set; }

    /// <summary>
    /// Opens (or creates) the log file and begins accepting entries.
    /// Safe to call when already enabled.
    /// </summary>
    public void Enable()
    {
        lock (_lock)
        {
            if (IsEnabled) return;

            var logsDir = Path.Combine(AppContext.BaseDirectory, "Logs");
            Directory.CreateDirectory(logsDir);

            var fileName = $"Jack Logger {_startupTime:yyyy-MM-dd HH-mm-ss}.txt";
            var path = Path.Combine(logsDir, fileName);

            _writer = new StreamWriter(path, append: true, Encoding.UTF8) { AutoFlush = true };
            IsEnabled = true;
        }
    }

    /// <summary>Stops writing and closes the log file. Safe to call when already disabled.</summary>
    public void Disable()
    {
        lock (_lock)
        {
            if (!IsEnabled) return;
            _writer?.Dispose();
            _writer = null;
            IsEnabled = false;
        }
    }

    /// <summary>
    /// Writes a single <paramref name="entry"/> to the log file.
    /// No-op when file logging is disabled.
    /// </summary>
    public void WriteEntry(LogEntry entry)
    {
        lock (_lock)
        {
            if (!IsEnabled || _writer is null) return;
            _writer.WriteLine(FormatEntry(entry));
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Disable();
    }

    // -------------------------------------------------------------------------

    private static string FormatEntry(LogEntry entry)
    {
        var tags = entry.Tags.Length > 0
            ? $" | Tags: {string.Join(", ", entry.Tags)}"
            : string.Empty;

        return $"[{entry.Timestamp}] [{entry.Severity,-11}] {entry.Source}::{entry.Method}({entry.Line}) {entry.Message}{tags}";
    }
}
