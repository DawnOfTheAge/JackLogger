using JackLogger.Monitoring.Correlation;
using JackLogger.Monitoring.Helpers;
using JackLogger.Monitoring.Models;

namespace JackLogger.Monitoring.Tests;

public sealed class AlertCorrelatorTests
{
    private static AlertRecord RuleAlert(string service, string ruleName = "r1", string severity = "warning") =>
        new()
        {
            AlertType   = AlertType.Rule,
            Service     = service,
            Severity    = severity,
            TriggeredAt = DateTimeOffset.UtcNow,
            Description = "rule fired",
            Fingerprint = AlertFingerprint.Compute("rule", service, ruleName, severity),
            RuleName    = ruleName
        };

    private static AlertRecord AnomalyAlert(string service, string metric = "error_rate", string severity = "high") =>
        new()
        {
            AlertType   = AlertType.Anomaly,
            Service     = service,
            Severity    = severity,
            TriggeredAt = DateTimeOffset.UtcNow,
            Description = "anomaly detected",
            Fingerprint = AlertFingerprint.Compute("anomaly", service, metric, severity),
            MetricName  = metric,
            ZScore      = 4.0
        };

    // ── Rule alerts ───────────────────────────────────────────────────────────

    [Fact]
    public void RuleAlert_AlwaysEmitted()
    {
        var c     = new AlertCorrelator();
        var alert = RuleAlert("svc-a");
        var result = c.TryEmit(alert, DateTime.UtcNow);
        Assert.NotNull(result);
    }

    // ── Anomaly suppression by rule ───────────────────────────────────────────

    [Fact]
    public void AnomalyAlert_Suppressed_WhenRuleAlertFiredForSameService()
    {
        var c   = new AlertCorrelator();
        var now = DateTime.UtcNow;

        c.TryEmit(RuleAlert("svc-a"),   now);
        var result = c.TryEmit(AnomalyAlert("svc-a"), now.AddSeconds(10));

        Assert.Null(result);
    }

    [Fact]
    public void AnomalyAlert_NotSuppressed_ByRuleAlertForDifferentService()
    {
        var c   = new AlertCorrelator();
        var now = DateTime.UtcNow;

        c.TryEmit(RuleAlert("svc-a"), now);
        var result = c.TryEmit(AnomalyAlert("svc-b"), now.AddSeconds(5));

        Assert.NotNull(result);
    }

    [Fact]
    public void AnomalyAlert_Emitted_WhenNoRuleAlertExists()
    {
        var c      = new AlertCorrelator();
        var result = c.TryEmit(AnomalyAlert("svc-a"), DateTime.UtcNow);
        Assert.NotNull(result);
    }

    [Fact]
    public void AnomalyAlert_NotSuppressed_AfterRuleAlertExpires()
    {
        var c   = new AlertCorrelator(suppressionWindow: TimeSpan.FromMinutes(5));
        var now = DateTime.UtcNow;

        // Rule alert 6 minutes ago — outside suppression window
        c.TryEmit(RuleAlert("svc-a"), now.AddMinutes(-6));

        // Prune happens on next call
        var result = c.TryEmit(AnomalyAlert("svc-a"), now);

        Assert.NotNull(result);
    }

    // ── Fingerprint deduplication ─────────────────────────────────────────────

    [Fact]
    public void Duplicate_Fingerprint_Suppressed()
    {
        var c     = new AlertCorrelator();
        var alert = RuleAlert("svc-a");
        var now   = DateTime.UtcNow;

        var first  = c.TryEmit(alert, now);
        var second = c.TryEmit(alert, now.AddSeconds(5)); // same fingerprint

        Assert.NotNull(first);
        Assert.Null(second);
    }

    [Fact]
    public void Different_Fingerprints_BothEmitted()
    {
        var c   = new AlertCorrelator();
        var now = DateTime.UtcNow;

        var r1 = c.TryEmit(RuleAlert("svc-a", "rule-1"), now);
        var r2 = c.TryEmit(RuleAlert("svc-a", "rule-2"), now.AddSeconds(1));

        Assert.NotNull(r1);
        Assert.NotNull(r2);
    }

    [Fact]
    public void Duplicate_AllowedAfterSuppressionWindowExpires()
    {
        var c   = new AlertCorrelator(suppressionWindow: TimeSpan.FromMinutes(5));
        var alert = RuleAlert("svc-a");
        var now = DateTime.UtcNow;

        c.TryEmit(alert, now);
        var second = c.TryEmit(alert, now.AddMinutes(6)); // window expired

        Assert.NotNull(second);
    }

    // ── Anomaly suppression is one-way ────────────────────────────────────────

    [Fact]
    public void RuleAlert_NotSuppressed_EvenIfPreviousAnomalyExists()
    {
        var c   = new AlertCorrelator();
        var now = DateTime.UtcNow;

        c.TryEmit(AnomalyAlert("svc-a"), now);
        var result = c.TryEmit(RuleAlert("svc-a", "new-rule"), now.AddSeconds(5));

        Assert.NotNull(result);
    }

    // ── Internal state ────────────────────────────────────────────────────────

    [Fact]
    public void RecentAlerts_PrunedOnNextCall()
    {
        var c   = new AlertCorrelator(suppressionWindow: TimeSpan.FromMinutes(1));
        var now = DateTime.UtcNow;

        c.TryEmit(RuleAlert("svc-a", "r1"), now.AddMinutes(-5));
        c.TryEmit(RuleAlert("svc-a", "r2"), now); // this call prunes the old one

        Assert.Equal(1, c.RecentCount);
    }
}
