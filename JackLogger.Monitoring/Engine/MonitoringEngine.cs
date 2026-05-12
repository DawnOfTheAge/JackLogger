using JackLogger.Monitoring.Alerting;
using JackLogger.Monitoring.Anomaly;
using JackLogger.Monitoring.Buffer;
using JackLogger.Monitoring.Correlation;
using JackLogger.Monitoring.Helpers;
using JackLogger.Monitoring.Models;
using JackLoggerClient;

namespace JackLogger.Monitoring.Engine;

/// <summary>
/// Orchestrates the full monitoring pipeline:
///  • Receives log entries via <see cref="FeedEntry"/>.
///  • Evaluates all rule-based alerts every 10 seconds.
///  • Updates baselines and detects anomalies every 30 seconds.
///  • Correlates and deduplicates before emitting via <see cref="AlertEmitted"/>.
///
/// A single <see cref="SemaphoreSlim"/> serialises evaluation ticks so that overlapping
/// timer callbacks are skipped rather than queued.
/// </summary>
public sealed class MonitoringEngine : IDisposable
{
    // ── Tunables ──────────────────────────────────────────────────────────────
    private static readonly TimeSpan MaxBufferAge   = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan RuleInterval   = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan AnomalyInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan AnomalyWindow  = TimeSpan.FromMinutes(1);

    // ── Core components ───────────────────────────────────────────────────────
    private readonly LogTimeSeriesBuffer _buffer     = new(MaxBufferAge);
    private readonly HashSet<string>     _seenServices = new(StringComparer.OrdinalIgnoreCase);
    private readonly object              _seenLock   = new();
    private readonly List<AlertRule>     _rules;
    private readonly RuleEvaluator       _evaluator  = new();
    private readonly BaselineTracker     _baseline;
    private readonly AnomalyDetector     _anomaly;
    private readonly AlertCorrelator     _correlator = new();

    // ── Timer concurrency guard ───────────────────────────────────────────────
    private readonly SemaphoreSlim _evalLock = new(1, 1);
    private readonly Timer         _ruleTimer;
    private readonly Timer         _anomalyTimer;
    private bool                   _disposed;

    // ── Public API ────────────────────────────────────────────────────────────

    /// <summary>Raised (on a thread-pool thread) each time an alert passes correlation.</summary>
    public event Action<AlertRecord>? AlertEmitted;

    public MonitoringEngine(IEnumerable<AlertRule> rules, double emaAlpha = 0.001)
    {
        _rules    = rules.ToList();
        _baseline = new BaselineTracker(emaAlpha);
        _anomaly  = new AnomalyDetector(_baseline);

        _ruleTimer    = new Timer(OnRuleTimer,    null, RuleInterval,    RuleInterval);
        _anomalyTimer = new Timer(OnAnomalyTimer, null, AnomalyInterval, AnomalyInterval);
    }

    /// <summary>Called from the TCP listener (any thread). Fast: just buffers the entry.</summary>
    public void FeedEntry(LogEntry entry)
    {
        _buffer.Add(entry);
        var service = ServiceResolver.GetService(entry);
        lock (_seenLock) _seenServices.Add(service);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _ruleTimer.Dispose();
        _anomalyTimer.Dispose();
        _evalLock.Dispose();
    }

    // ── Timer callbacks ───────────────────────────────────────────────────────

    private void OnRuleTimer(object? _)    => RunEval(EvaluateRules);
    private void OnAnomalyTimer(object? _) => RunEval(EvaluateAnomalies);

    private void RunEval(Action action)
    {
        if (!_evalLock.Wait(0)) return; // skip tick — previous eval still running
        try   { action(); }
        catch { /* don't crash the timer thread */ }
        finally { _evalLock.Release(); }
    }

    // ── Evaluation ────────────────────────────────────────────────────────────

    private void EvaluateRules()
    {
        if (_rules.Count == 0) return;

        var now         = DateTime.UtcNow;
        var maxWindow   = _rules.Max(r => r.Window);
        var fullSnapshot = _buffer.SnapshotWithTime(maxWindow);
        var seen        = GetSeenSnapshot();

        foreach (var rule in _rules)
        {
            var alert = _evaluator.Evaluate(rule, fullSnapshot, seen, now);
            if (alert is not null) Emit(alert, now);
        }
    }

    private void EvaluateAnomalies()
    {
        var now      = DateTime.UtcNow;
        var snapshot = _buffer.Snapshot(AnomalyWindow);

        _baseline.Update(snapshot);

        foreach (var anomaly in _anomaly.Detect(snapshot, now))
            Emit(anomaly, now);
    }

    private void Emit(AlertRecord alert, DateTime utcNow)
    {
        var toEmit = _correlator.TryEmit(alert, utcNow);
        if (toEmit is not null)
            AlertEmitted?.Invoke(toEmit);
    }

    private HashSet<string> GetSeenSnapshot()
    {
        lock (_seenLock)
            return new HashSet<string>(_seenServices, StringComparer.OrdinalIgnoreCase);
    }
}
