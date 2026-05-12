using JackLogger.Monitoring.Helpers;
using JackLoggerClient;

namespace JackLogger.Monitoring.Anomaly;

/// <summary>
/// Maintains per-service EMA baselines for error_rate, warn_rate, and log_volume.
/// Updated every 30 s with the current 1-minute window from the buffer.
/// </summary>
public sealed class BaselineTracker
{
    private readonly double _alpha;
    private readonly Dictionary<string, ServiceBaseline> _baselines = new();
    private readonly object _lock = new();

    /// <param name="alpha">
    /// EMA smoothing factor.  Default 0.001 gives a half-life of ~5.8 h at 30 s update intervals,
    /// producing a multi-day rolling baseline that adapts slowly to structural shifts.
    /// </param>
    public BaselineTracker(double alpha = 0.001) => _alpha = alpha;

    /// <summary>Feeds one 1-minute window snapshot into the EMA for each service.</summary>
    public void Update(IReadOnlyList<LogEntry> oneMinuteWindow)
    {
        var grouped = oneMinuteWindow.GroupBy(e => ServiceResolver.GetService(e));

        lock (_lock)
        {
            foreach (var group in grouped)
            {
                var service = group.Key;
                if (!_baselines.TryGetValue(service, out var baseline))
                    _baselines[service] = baseline = new ServiceBaseline(_alpha);

                var list   = group.ToList();
                int total  = list.Count;
                int errors = list.Count(e => e.Severity >= LogLevel.Error);
                int warns  = list.Count(e => e.Severity == LogLevel.Warning);

                baseline.ErrorRate.Update(total > 0 ? (double)errors / total : 0.0);
                baseline.WarnRate .Update(total > 0 ? (double)warns  / total : 0.0);
                baseline.Volume   .Update(total);
            }
        }
    }

    /// <summary>Returns a read-only snapshot of the current baselines (by value, not by reference).</summary>
    public IReadOnlyDictionary<string, ServiceBaseline> GetBaselines()
    {
        lock (_lock)
            return new Dictionary<string, ServiceBaseline>(_baselines);
    }
}
