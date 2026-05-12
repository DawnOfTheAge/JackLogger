using JackLogger.Monitoring.Models;

namespace JackLogger.Monitoring.Correlation;

/// <summary>
/// Deduplicates and correlates alerts before emission.
/// Rules:
///  1. Anomaly alerts are suppressed when a rule alert for the same service fired in the last 5 min.
///  2. Any alert whose fingerprint matches a recently emitted alert is suppressed (dedup).
/// All state is guarded by an internal lock — safe for concurrent calls.
/// </summary>
public sealed class AlertCorrelator
{
    private readonly TimeSpan _suppressionWindow;
    private readonly List<(AlertRecord Alert, DateTime EmittedAt)> _recent = new();
    private readonly object _lock = new();

    public AlertCorrelator(TimeSpan? suppressionWindow = null)
        => _suppressionWindow = suppressionWindow ?? TimeSpan.FromMinutes(5);

    /// <summary>
    /// Returns <paramref name="alert"/> if it should be emitted, or <c>null</c> if suppressed.
    /// </summary>
    public AlertRecord? TryEmit(AlertRecord alert, DateTime utcNow)
    {
        lock (_lock)
        {
            Prune(utcNow);

            // Suppress anomaly if an overlapping rule alert exists for the same service
            if (alert.AlertType == AlertType.Anomaly)
            {
                bool covered = _recent.Any(r =>
                    r.Alert.AlertType == AlertType.Rule &&
                    string.Equals(r.Alert.Service, alert.Service, StringComparison.OrdinalIgnoreCase));
                if (covered) return null;
            }

            // Deduplicate by fingerprint within the suppression window
            bool duplicate = _recent.Any(r =>
                string.Equals(r.Alert.Fingerprint, alert.Fingerprint, StringComparison.Ordinal));
            if (duplicate) return null;

            _recent.Add((alert, utcNow));
            return alert;
        }
    }

    /// <summary>Exposes the count of currently tracked recent alerts (for testing).</summary>
    public int RecentCount
    {
        get { lock (_lock) return _recent.Count; }
    }

    private void Prune(DateTime utcNow)
    {
        var cutoff = utcNow - _suppressionWindow;
        _recent.RemoveAll(r => r.EmittedAt < cutoff);
    }
}
