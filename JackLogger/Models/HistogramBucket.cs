using JackLoggerClient;

namespace JackLogger.Models;

/// <summary>A single time-bucket in the log histogram with per-level entry counts.</summary>
public sealed class HistogramBucket
{
    /// <summary>Inclusive start of this bucket.</summary>
    public DateTime Start { get; }

    /// <summary>Exclusive end of this bucket (= start of the next bucket).</summary>
    public DateTime End { get; }

    internal Dictionary<LogLevel, int> Counts { get; } = new();

    /// <summary>Total entries across all levels in this bucket.</summary>
    public int Total => Counts.Values.Sum();

    /// <summary>Entry count for a specific severity level.</summary>
    public int GetCount(LogLevel level) =>
        Counts.TryGetValue(level, out var c) ? c : 0;

    public HistogramBucket(DateTime start, DateTime end)
    {
        Start = start;
        End   = end;
    }
}
