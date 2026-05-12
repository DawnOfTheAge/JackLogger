using JackLogger.Monitoring.Helpers;
using JackLogger.Monitoring.Models;
using JackLoggerClient;

namespace JackLogger.Monitoring.Anomaly;

/// <summary>
/// Computes per-service z-scores for the current 1-minute window vs the EMA baseline.
/// Emits an <see cref="AlertRecord"/> for each metric where |z| ≥ 3σ.
/// </summary>
public sealed class AnomalyDetector
{
    /// <summary>Minimum baseline samples before anomaly alerts are emitted (bootstrap guard).</summary>
    public const int MinSamples = 10;

    public const double ZScoreThreshold = 3.0;

    private readonly BaselineTracker _tracker;

    public AnomalyDetector(BaselineTracker tracker) => _tracker = tracker;

    /// <summary>
    /// Checks <paramref name="oneMinuteWindow"/> against the current baselines.
    /// Returns one <see cref="AlertRecord"/> per anomalous (service, metric) pair.
    /// </summary>
    public List<AlertRecord> Detect(IReadOnlyList<LogEntry> oneMinuteWindow, DateTime evalTime)
    {
        var results   = new List<AlertRecord>();
        var baselines = _tracker.GetBaselines();

        foreach (var group in oneMinuteWindow.GroupBy(e => ServiceResolver.GetService(e)))
        {
            var service = group.Key;
            if (!baselines.TryGetValue(service, out var baseline)) continue;

            var list   = group.ToList();
            int total  = list.Count;
            int errors = list.Count(e => e.Severity >= LogLevel.Error);
            int warns  = list.Count(e => e.Severity == LogLevel.Warning);

            double currentErrorRate = total > 0 ? (double)errors / total : 0.0;
            double currentWarnRate  = total > 0 ? (double)warns  / total : 0.0;
            double currentVolume    = total;

            CheckMetric(service, "error_rate", currentErrorRate, baseline.ErrorRate, evalTime, results);
            CheckMetric(service, "warn_rate",  currentWarnRate,  baseline.WarnRate,  evalTime, results);
            CheckMetric(service, "log_volume", currentVolume,    baseline.Volume,    evalTime, results);
        }

        return results;
    }

    private static void CheckMetric(
        string service, string metricName, double current,
        MetricBaseline baseline, DateTime evalTime, List<AlertRecord> results)
    {
        if (baseline.SampleCount < MinSamples) return;

        double z = baseline.ZScore(current);
        if (Math.Abs(z) < ZScoreThreshold) return;

        var severity = Math.Abs(z) >= 5.0 ? "critical" : "high";

        results.Add(new AlertRecord
        {
            AlertType     = AlertType.Anomaly,
            Service       = service,
            Severity      = severity,
            TriggeredAt   = new DateTimeOffset(evalTime, TimeSpan.Zero),
            Description   = $"Anomaly in {metricName} for '{service}': " +
                            $"z-score {z:F2}σ (current: {current:G4}, expected: {baseline.Mean:G4})",
            Fingerprint   = AlertFingerprint.Compute("anomaly", service, metricName, severity),
            MetricName    = metricName,
            CurrentValue  = current,
            ExpectedValue = baseline.Mean,
            ZScore        = z
        });
    }
}
