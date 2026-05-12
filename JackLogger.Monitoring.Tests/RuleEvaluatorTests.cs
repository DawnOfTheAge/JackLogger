using JackLogger.Monitoring.Alerting;
using JackLogger.Monitoring.Buffer;
using JackLogger.Monitoring.Models;
using JackLoggerClient;

namespace JackLogger.Monitoring.Tests;

public sealed class RuleEvaluatorTests
{
    private static LogEntry Error(string message = "err", string service = "svc-a") =>
        new() { Severity = LogLevel.Error, Timestamp = "2024-01-01 00:00:00.000",
                Source = service, Message = message, Tags = [] };

    private static LogEntry Info(string message = "ok", string service = "svc-a") =>
        new() { Severity = LogLevel.Information, Timestamp = "2024-01-01 00:00:00.000",
                Source = service, Message = message, Tags = [] };

    private static LogEntry Tagged(string taggedService) =>
        new() { Severity = LogLevel.Information, Timestamp = "2024-01-01 00:00:00.000",
                Source = "file.cs", Message = "ok", Tags = [$"service:{taggedService}"] };

    private static AlertRule MakeRule(string condition, string window = "1m", string cooldown = "5m") =>
        new() { Name = "test", Condition = ConditionParser.Parse(condition),
                Window = RuleParser.ParseDuration(window),
                Cooldown = RuleParser.ParseDuration(cooldown), Severity = "warning" };

    private static IReadOnlyList<(DateTime IngestTime, LogEntry Entry)> Snapshot(
        params LogEntry[] entries) =>
        Snapshot(DateTime.UtcNow, entries);

    private static IReadOnlyList<(DateTime IngestTime, LogEntry Entry)> Snapshot(
        DateTime ingestTime, params LogEntry[] entries) =>
        entries.Select(e => (ingestTime, e)).ToList();

    private readonly RuleEvaluator _ev = new();

    // ── rate() ────────────────────────────────────────────────────────────────

    [Fact]
    public void Rate_Fires_WhenErrorRateExceedsThreshold()
    {
        var rule     = MakeRule("rate(level=ERROR) > 0.05");
        var entries  = Snapshot(Error(), Error(), Error(), Info(), Info()); // 3/5 = 60%
        var seen     = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var alert    = _ev.Evaluate(rule, entries, seen, DateTime.UtcNow);

        Assert.NotNull(alert);
        Assert.Equal(AlertType.Rule, alert.AlertType);
        Assert.Equal("test", alert.RuleName);
    }

    [Fact]
    public void Rate_DoesNotFire_WhenBelowThreshold()
    {
        var rule    = MakeRule("rate(level=ERROR) > 0.5");
        var entries = Snapshot(Error(), Info(), Info(), Info(), Info()); // 1/5 = 20%
        var alert   = _ev.Evaluate(rule, entries, new HashSet<string>(), DateTime.UtcNow);

        Assert.Null(alert);
    }

    [Fact]
    public void Rate_PercentNotation_EquivalentToDecimal()
    {
        var ruleDecimal = MakeRule("rate(level=ERROR) > 0.05");
        var rulePercent = MakeRule("rate(level=ERROR) > 5%");
        var entries     = Snapshot(Error(), Error(), Error(), Info(), Info()); // 60%
        var seen        = new HashSet<string>();
        var now         = DateTime.UtcNow;

        bool d = _ev.Evaluate(ruleDecimal, entries, seen, now) is not null;
        bool p = _ev.Evaluate(rulePercent, entries, seen, now) is not null;

        Assert.Equal(d, p);
    }

    [Fact]
    public void Rate_DoesNotFire_OnEmptyWindow()
    {
        var rule  = MakeRule("rate(level=ERROR) > 0.01");
        var alert = _ev.Evaluate(rule, [], new HashSet<string>(), DateTime.UtcNow);
        Assert.Null(alert);
    }

    // ── count() ───────────────────────────────────────────────────────────────

    [Fact]
    public void Count_Fires_WhenMatchingEntriesReachThreshold()
    {
        var rule    = MakeRule("count(message~=payment_failed) >= 3");
        var entries = Snapshot(
            Error("payment_failed: txn 1"), Error("payment_failed: txn 2"),
            Error("payment_failed: txn 3"), Info("ok"));
        var alert   = _ev.Evaluate(rule, entries, new HashSet<string>(), DateTime.UtcNow);

        Assert.NotNull(alert);
    }

    [Fact]
    public void Count_DoesNotFire_BelowThreshold()
    {
        var rule    = MakeRule("count(message~=payment_failed) >= 10");
        var entries = Snapshot(Error("payment_failed: txn 1"), Error("payment_failed: txn 2"));
        var alert   = _ev.Evaluate(rule, entries, new HashSet<string>(), DateTime.UtcNow);

        Assert.Null(alert);
    }

    [Fact]
    public void Count_Exact_Equals_Operator()
    {
        var rule    = MakeRule("count(level=ERROR) == 2");
        var entries = Snapshot(Error(), Error());
        var alert   = _ev.Evaluate(rule, entries, new HashSet<string>(), DateTime.UtcNow);

        Assert.NotNull(alert);
    }

    // ── absence() ─────────────────────────────────────────────────────────────

    [Fact]
    public void Absence_Fires_WhenKnownServiceHasNoEntries()
    {
        var rule    = MakeRule("absence(service=worker-3)");
        var entries = Snapshot(Info("heartbeat", "worker-1"), Info("heartbeat", "worker-2"));
        var seen    = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "worker-3" };
        var alert   = _ev.Evaluate(rule, entries, seen, DateTime.UtcNow);

        Assert.NotNull(alert);
    }

    [Fact]
    public void Absence_DoesNotFire_ForNeverSeenService()
    {
        var rule    = MakeRule("absence(service=worker-3)");
        var entries = Snapshot(Info("heartbeat", "worker-1"));
        var seen    = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // worker-3 never seen
        var alert   = _ev.Evaluate(rule, entries, seen, DateTime.UtcNow);

        Assert.Null(alert);
    }

    [Fact]
    public void Absence_DoesNotFire_WhenServiceHasEntries()
    {
        var rule    = MakeRule("absence(service=worker-3)");
        var entries = Snapshot(Info("heartbeat", "worker-3"));
        var seen    = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "worker-3" };
        var alert   = _ev.Evaluate(rule, entries, seen, DateTime.UtcNow);

        Assert.Null(alert);
    }

    // ── Cooldown ─────────────────────────────────────────────────────────────

    [Fact]
    public void Cooldown_SuppressesRefire()
    {
        var rule    = MakeRule("rate(level=ERROR) > 0.05", cooldown: "10m");
        var entries = Snapshot(Error(), Error(), Error(), Info(), Info());
        var seen    = new HashSet<string>();
        var now     = DateTime.UtcNow;

        var first  = _ev.Evaluate(rule, entries, seen, now);
        var second = _ev.Evaluate(rule, entries, seen, now.AddMinutes(1)); // still in cooldown

        Assert.NotNull(first);
        Assert.Null(second);
    }

    [Fact]
    public void Cooldown_AllowsRefireAfterExpiry()
    {
        var rule    = MakeRule("rate(level=ERROR) > 0.05", cooldown: "1m");
        var seen    = new HashSet<string>();
        var now     = DateTime.UtcNow;

        // First eval at 'now' — entries ingested at 'now' are within the 1m window
        var entries1 = Snapshot(now, Error(), Error(), Error(), Info(), Info());
        _ev.Evaluate(rule, entries1, seen, now);

        // Second eval at now+2m — entries ingested at now+90s are within the 1m window
        var entries2 = Snapshot(now.AddSeconds(90), Error(), Error(), Error(), Info(), Info());
        var second   = _ev.Evaluate(rule, entries2, seen, now.AddMinutes(2));

        Assert.NotNull(second);
    }

    // ── Service via tag ───────────────────────────────────────────────────────

    [Fact]
    public void Absence_ResolvesServiceFromTag()
    {
        var rule    = MakeRule("absence(service=payment-svc)");
        var entries = Snapshot(Tagged("worker-1")); // no payment-svc entries
        var seen    = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "payment-svc" };
        var alert   = _ev.Evaluate(rule, entries, seen, DateTime.UtcNow);

        Assert.NotNull(alert);
    }

    // ── Fingerprint ───────────────────────────────────────────────────────────

    [Fact]
    public void Alert_HasNonEmptyFingerprint()
    {
        var rule    = MakeRule("count(level=ERROR) >= 1");
        var entries = Snapshot(Error());
        var alert   = _ev.Evaluate(rule, entries, new HashSet<string>(), DateTime.UtcNow);

        Assert.NotNull(alert);
        Assert.NotEmpty(alert!.Fingerprint);
    }
}
