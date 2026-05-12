using System.Text.Json.Serialization;

namespace JackLogger.Monitoring.Models;

/// <summary>Unified alert record emitted by both the rule evaluator and anomaly detector.</summary>
public sealed record AlertRecord
{
    [JsonPropertyName("alert_type")]
    public AlertType AlertType { get; init; }

    [JsonPropertyName("service")]
    public string Service { get; init; } = string.Empty;

    [JsonPropertyName("severity")]
    public string Severity { get; init; } = string.Empty;

    [JsonPropertyName("triggered_at")]
    public DateTimeOffset TriggeredAt { get; init; }

    [JsonPropertyName("description")]
    public string Description { get; init; } = string.Empty;

    /// <summary>Stable SHA-256 prefix hash of alert_type|service|rule_or_metric|severity.</summary>
    [JsonPropertyName("fingerprint")]
    public string Fingerprint { get; init; } = string.Empty;

    // ── Rule-specific fields ──────────────────────────────────────────────────

    [JsonPropertyName("rule_name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RuleName { get; init; }

    // ── Anomaly-specific fields ───────────────────────────────────────────────

    [JsonPropertyName("metric_name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MetricName { get; init; }

    [JsonPropertyName("current_value")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? CurrentValue { get; init; }

    [JsonPropertyName("expected_value")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ExpectedValue { get; init; }

    [JsonPropertyName("z_score")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ZScore { get; init; }
}
