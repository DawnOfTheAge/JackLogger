using JackLoggerClient;

namespace JackLogger.Monitoring.Buffer;

/// <summary>
/// Thread-safe rolling buffer of log entries keyed on ingest time (UTC wall clock).
/// Using ingest time avoids clock-skew issues with multi-client, out-of-order delivery.
/// </summary>
public sealed class LogTimeSeriesBuffer
{
    private readonly TimeSpan _maxAge;
    private readonly List<(DateTime IngestTime, LogEntry Entry)> _entries = new();
    private readonly object _lock = new();

    public LogTimeSeriesBuffer(TimeSpan maxAge) => _maxAge = maxAge;

    /// <summary>Adds <paramref name="entry"/> to the buffer and prunes entries older than maxAge.</summary>
    public void Add(LogEntry entry)
    {
        var now    = DateTime.UtcNow;
        var cutoff = now - _maxAge;
        lock (_lock)
        {
            _entries.Add((now, entry));
            // List is append-ordered by ingest time, so prune from the front
            int i = 0;
            while (i < _entries.Count && _entries[i].IngestTime < cutoff) i++;
            if (i > 0) _entries.RemoveRange(0, i);
        }
    }

    /// <summary>
    /// Returns all (IngestTime, LogEntry) pairs ingested within the last <paramref name="maxWindow"/>.
    /// Call once per evaluation cycle with the maximum window needed, then filter per-rule.
    /// </summary>
    public IReadOnlyList<(DateTime IngestTime, LogEntry Entry)> SnapshotWithTime(TimeSpan maxWindow)
    {
        var cutoff = DateTime.UtcNow - maxWindow;
        lock (_lock)
            return _entries.Where(e => e.IngestTime >= cutoff).ToList();
    }

    /// <summary>Convenience overload that returns only entries (no ingest timestamp).</summary>
    public IReadOnlyList<LogEntry> Snapshot(TimeSpan window)
    {
        var cutoff = DateTime.UtcNow - window;
        lock (_lock)
            return _entries.Where(e => e.IngestTime >= cutoff).Select(e => e.Entry).ToList();
    }
}
