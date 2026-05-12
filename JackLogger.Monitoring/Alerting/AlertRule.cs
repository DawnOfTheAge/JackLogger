namespace JackLogger.Monitoring.Alerting;

/// <summary>A single named alert rule parsed from the YAML DSL.</summary>
public sealed class AlertRule
{
    public string              Name      { get; init; } = string.Empty;
    public ConditionExpression Condition { get; init; } = null!;
    public TimeSpan            Window    { get; init; }
    public TimeSpan            Cooldown  { get; init; }
    public string              Severity  { get; init; } = "warning";

    private DateTime? _lastFired;

    public bool IsOnCooldown(DateTime utcNow) =>
        _lastFired.HasValue && (utcNow - _lastFired.Value) < Cooldown;

    public void MarkFired(DateTime utcNow) => _lastFired = utcNow;
}
