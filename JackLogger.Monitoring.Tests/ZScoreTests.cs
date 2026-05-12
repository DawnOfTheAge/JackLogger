using JackLogger.Monitoring.Anomaly;
using JackLogger.Monitoring.Models;
using JackLoggerClient;

namespace JackLogger.Monitoring.Tests;

public sealed class ZScoreTests
{
    // ── MetricBaseline unit tests ─────────────────────────────────────────────

    [Fact]
    public void EMA_Mean_ConvergesOnConstantInput()
    {
        var b = new MetricBaseline(alpha: 0.1);
        for (int i = 0; i < 200; i++) b.Update(10.0);

        Assert.True(Math.Abs(b.Mean - 10.0) < 0.01,
            $"Mean should converge to 10.0, got {b.Mean}");
    }

    [Fact]
    public void EMA_Variance_IsZeroForConstantInput()
    {
        var b = new MetricBaseline(alpha: 0.1);
        for (int i = 0; i < 100; i++) b.Update(5.0);

        Assert.True(b.Variance < 1e-6,
            $"Variance should be near 0 for constant input, got {b.Variance}");
    }

    [Fact]
    public void EMA_Variance_IsPositiveForVariableInput()
    {
        var b = new MetricBaseline(alpha: 0.1);
        var rng = new Random(42);
        for (int i = 0; i < 100; i++) b.Update(rng.NextDouble());

        Assert.True(b.Variance > 0, "Variance should be positive for variable input");
    }

    [Fact]
    public void ZScore_IsZero_WhenVarianceIsZero()
    {
        var b = new MetricBaseline(alpha: 0.1);
        for (int i = 0; i < 50; i++) b.Update(3.0);

        double z = b.ZScore(3.0);
        Assert.Equal(0.0, z);
    }

    [Fact]
    public void ZScore_IsAccurate_ForKnownDeviation()
    {
        // Seed with zero-mean unit-variance-like data, then query a 3-sigma outlier
        var b = new MetricBaseline(alpha: 0.05);
        var rng = new Random(99);
        // Feed ~N(0, 0.01) → stdDev ≈ 0.1
        for (int i = 0; i < 500; i++)
            b.Update((rng.NextDouble() - 0.5) * 0.2); // range [-0.1, 0.1]

        double z = b.ZScore(b.Mean + 4 * b.StdDev);
        Assert.True(Math.Abs(z - 4.0) < 0.5,
            $"Z-score should be ~4 for a 4-stddev outlier, got {z}");
    }

    [Fact]
    public void SampleCount_TracksUpdates()
    {
        var b = new MetricBaseline(0.1);
        Assert.Equal(0, b.SampleCount);
        b.Update(1.0); b.Update(2.0); b.Update(3.0);
        Assert.Equal(3, b.SampleCount);
    }

    // ── AnomalyDetector integration tests ────────────────────────────────────

    private static LogEntry MakeEntry(LogLevel level, string service = "svc") =>
        new() { Severity = level, Timestamp = "2024-01-01 00:00:00.000",
                Source = service, Message = "msg", Tags = [] };

    private static List<LogEntry> MakeWindow(int total, int errors, string service = "svc")
    {
        var list = new List<LogEntry>();
        for (int i = 0; i < errors; i++) list.Add(MakeEntry(LogLevel.Error,       service));
        for (int i = errors; i < total; i++) list.Add(MakeEntry(LogLevel.Information, service));
        return list;
    }

    [Fact]
    public void AnomalyDetector_NoAlert_BeforeMinSamples()
    {
        var tracker  = new BaselineTracker(alpha: 0.1);
        var detector = new AnomalyDetector(tracker);

        // Feed only 5 updates (below MinSamples = 10)
        var normalWindow = MakeWindow(100, 2);
        for (int i = 0; i < 5; i++) tracker.Update(normalWindow);

        // Spike
        var spikeWindow = MakeWindow(100, 90);
        var alerts = detector.Detect(spikeWindow, DateTime.UtcNow);

        Assert.Empty(alerts);
    }

    [Fact]
    public void AnomalyDetector_EmitsAlert_AfterBootstrap_OnSpike()
    {
        var tracker  = new BaselineTracker(alpha: 0.1);
        var detector = new AnomalyDetector(tracker);

        // Build a baseline with natural variance (1–5 errors per 100 entries)
        var rng = new Random(42);
        for (int i = 0; i < AnomalyDetector.MinSamples + 30; i++)
            tracker.Update(MakeWindow(100, rng.Next(1, 6)));

        // Extreme spike: 80% error rate — many sigma above the ~2-4% baseline
        var spikeWindow = MakeWindow(100, 80);
        var alerts = detector.Detect(spikeWindow, DateTime.UtcNow);

        Assert.Contains(alerts, a => a.MetricName == "error_rate");
        Assert.All(alerts.Where(a => a.MetricName == "error_rate"),
            a => Assert.True(Math.Abs(a.ZScore!.Value) >= AnomalyDetector.ZScoreThreshold));
    }

    [Fact]
    public void AnomalyDetector_AlertRecord_HasRequiredFields()
    {
        var tracker  = new BaselineTracker(alpha: 0.1);
        var detector = new AnomalyDetector(tracker);

        var rng = new Random(7);
        for (int i = 0; i < AnomalyDetector.MinSamples + 30; i++)
            tracker.Update(MakeWindow(100, rng.Next(1, 6), "payment-svc"));

        var spikeWindow = MakeWindow(100, 90, "payment-svc");
        var alerts = detector.Detect(spikeWindow, DateTime.UtcNow);

        var alert = alerts.FirstOrDefault(a => a.MetricName == "error_rate");
        Assert.NotNull(alert);
        Assert.Equal(AlertType.Anomaly, alert!.AlertType);
        Assert.Equal("payment-svc",     alert.Service);
        Assert.NotEmpty(alert.Fingerprint);
        Assert.NotNull(alert.CurrentValue);
        Assert.NotNull(alert.ExpectedValue);
        Assert.NotNull(alert.ZScore);
    }

    [Fact]
    public void AnomalyDetector_NoAlert_WhenWithinNormalRange()
    {
        var tracker  = new BaselineTracker(alpha: 0.1);
        var detector = new AnomalyDetector(tracker);

        var window = MakeWindow(100, 5);
        for (int i = 0; i < AnomalyDetector.MinSamples + 50; i++)
            tracker.Update(window);

        // Same as baseline — should not trigger
        var alerts = detector.Detect(window, DateTime.UtcNow);
        Assert.Empty(alerts);
    }
}
