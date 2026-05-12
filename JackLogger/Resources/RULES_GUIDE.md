# JackLogger – Alert Rules Guide

Rules are defined in `rules.yaml` (stored at `%APPDATA%\JackLogger\rules.yaml`).
The engine evaluates all rules every **10 seconds** against a rolling time-series buffer.
Click **📋 RULES** in the toolbar to open the file in your default text editor.

---

## File Structure

```yaml
rules:
  - name: MyRuleName        # unique identifier shown in alerts
    condition: "..."         # see Condition Syntax below
    window: 1m               # rolling evaluation window
    cooldown: 5m             # minimum time between re-fires
    severity: critical       # critical | high | warning | info
```

Multiple rules can be defined in the same file.

---

## Condition Syntax

### `rate(filter) > threshold`
Fires when the fraction of matching entries exceeds the threshold.

| Example | Meaning |
|---------|---------|
| `rate(level=ERROR) > 0.05` | More than 5 % of log lines are ERROR |
| `rate(level=Critical) > 0.01` | More than 1 % are Critical |
| `rate(service=payment-svc) > 0.5` | More than half the logs are from `payment-svc` |

Threshold can be written as a decimal (`0.05`) or percentage (`5%`).

---

### `count(filter) >= threshold`
Fires when the number of matching entries reaches or exceeds the threshold.

| Example | Meaning |
|---------|---------|
| `count(message~=payment_failed) >= 10` | 10+ messages matching regex `payment_failed` |
| `count(level=ERROR) >= 50` | 50 or more ERROR entries |
| `count(service=worker-3) >= 1` | At least one entry from `worker-3` |

Supported comparison operators: `>`, `>=`, `<`, `<=`, `==`

---

### `absence(filter)`
Fires when **no** matching entries appear within the window.
Only fires for services that have been seen before — prevents false positives at startup.

| Example | Meaning |
|---------|---------|
| `absence(service=worker-3)` | `worker-3` has gone silent |
| `absence(level=INFO)` | No INFO messages in the window |

---

## Filter Fields

| Field | Description | Operators |
|-------|-------------|-----------|
| `level` | Log severity (`DEBUG`, `INFO`, `WARNING`, `ERROR`, `Critical`) | `=` |
| `message` | Log message text | `=` (exact), `~=` (regex) |
| `service` | Service name from `service:X` or `service=X` tag; falls back to source filename | `=` |

---

## Window & Cooldown

| Field | Format | Examples |
|-------|--------|---------|
| `window` | `Ns`, `Nm`, `Nh`, `Nd` | `30s`, `2m`, `1h`, `1d` |
| `cooldown` | same | `1m`, `10m`, `1h` |

The engine keeps up to **15 minutes** of entries in the rolling buffer.
Windows longer than 15 minutes will only see the buffered portion.

---

## Severity Levels

| Value | Meaning |
|-------|---------|
| `critical` | Service-down / data-loss risk. Shown in red. |
| `high` | Significant degradation. Shown in orange. |
| `warning` | Potential issue worth watching. Shown in yellow. |
| `info` | Informational alert. |

---

## Anomaly Detection (automatic — no rules needed)

In addition to rule-based alerts, the engine runs **statistical anomaly detection** every 30 seconds:

- Tracks a rolling 7-day EMA baseline of `error_rate`, `warn_rate`, and `log_volume` **per service**.
- Fires an anomaly alert when the current 1-minute window deviates by **≥ 3σ** from the baseline.
- Severity is automatically `high` (≥ 3σ) or `critical` (≥ 5σ).
- Requires **10 baseline samples** before it can fire (bootstrap guard).
- Anomaly alerts are **suppressed** if a rule-based alert for the same service already fired in the last 5 minutes.

These alerts appear in the **Alerts** tab automatically — no configuration required.

---

## Alert Output

All alerts are appended as JSON lines to:

```
%APPDATA%\JackLogger\alerts.jsonl
```

Each alert contains:

```json
{
  "alert_type": "rule",          // "rule" or "anomaly"
  "service": "payment-svc",
  "severity": "critical",
  "triggered_at": "2025-01-01T12:00:00+00:00",
  "description": "Rule 'HighErrorRate': ERROR rate 8.3% > 5.0%",
  "fingerprint": "a1b2c3d4e5f6a1b2",
  "rule_name": "HighErrorRate",  // rule alerts only
  "metric_name": "error_rate",   // anomaly alerts only
  "current_value": 0.42,         // anomaly alerts only
  "expected_value": 0.02,        // anomaly alerts only
  "z_score": 4.8                 // anomaly alerts only
}
```

---

## Full Example

```yaml
rules:
  # Fire if more than 5% of log entries are errors in the last minute
  - name: HighErrorRate
    condition: "rate(level=ERROR) > 0.05"
    window: 1m
    cooldown: 5m
    severity: critical

  # Fire if 10+ payment_failed messages appear in 30 seconds
  - name: PaymentFailed
    condition: "count(message~=payment_failed) >= 10"
    window: 30s
    cooldown: 2m
    severity: high

  # Fire if worker-3 has been silent for 2 minutes
  - name: WorkerAbsent
    condition: "absence(service=worker-3)"
    window: 2m
    cooldown: 10m
    severity: warning

  # Fire if critical error rate exceeds 1%
  - name: HighCriticalRate
    condition: "rate(level=Critical) > 0.01"
    window: 1m
    cooldown: 10m
    severity: critical
```
