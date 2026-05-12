using System.Text.RegularExpressions;
using JackLogger.Monitoring.Helpers;
using JackLogger.Monitoring.Models;
using JackLoggerClient;

namespace JackLogger.Monitoring.Alerting;

/// <summary>
/// Evaluates <see cref="AlertRule"/> instances against a pre-taken buffer snapshot.
/// Thread-safe for reads; the caller must serialise concurrent calls via the engine lock.
/// </summary>
public sealed class RuleEvaluator
{
    /// <summary>
    /// Evaluates <paramref name="rule"/> against <paramref name="fullSnapshot"/>.
    /// Filters the snapshot to the rule's own window in-memory (no second buffer lock).
    /// </summary>
    /// <param name="rule">The rule to check.</param>
    /// <param name="fullSnapshot">Entries for the maximum window (with ingest timestamps).</param>
    /// <param name="seenServices">Snapshot of services observed so far (for absence checks).</param>
    /// <param name="evalTime">UTC time of this evaluation cycle (used for cooldown).</param>
    /// <returns>A fired <see cref="AlertRecord"/>, or <c>null</c> if not triggered or on cooldown.</returns>
    public AlertRecord? Evaluate(
        AlertRule rule,
        IReadOnlyList<(DateTime IngestTime, LogEntry Entry)> fullSnapshot,
        IReadOnlySet<string> seenServices,
        DateTime evalTime)
    {
        if (rule.IsOnCooldown(evalTime)) return null;

        var windowCutoff = evalTime - rule.Window;
        var entries = fullSnapshot
            .Where(e => e.IngestTime >= windowCutoff)
            .Select(e => e.Entry)
            .ToList();

        bool fired = rule.Condition.Function switch
        {
            FunctionType.Rate    => EvaluateRate(rule.Condition, entries),
            FunctionType.Count   => EvaluateCount(rule.Condition, entries),
            FunctionType.Absence => EvaluateAbsence(rule.Condition, entries, seenServices),
            _                    => false
        };

        if (!fired) return null;

        rule.MarkFired(evalTime);

        string service     = ResolveService(rule.Condition);
        string description = BuildDescription(rule, entries);

        return new AlertRecord
        {
            AlertType   = AlertType.Rule,
            Service     = service,
            Severity    = rule.Severity,
            TriggeredAt = new DateTimeOffset(evalTime, TimeSpan.Zero),
            Description = description,
            Fingerprint = AlertFingerprint.Compute("rule", service, rule.Name, rule.Severity),
            RuleName    = rule.Name
        };
    }

    // ── Condition evaluators ──────────────────────────────────────────────────

    private static bool EvaluateRate(ConditionExpression expr, List<LogEntry> entries)
    {
        if (entries.Count == 0) return false;
        int    matching = entries.Count(e => Matches(expr.Filter, e));
        double rate     = (double)matching / entries.Count;
        return Compare(rate, expr.CompareOp!.Value, expr.Threshold!.Value);
    }

    private static bool EvaluateCount(ConditionExpression expr, List<LogEntry> entries)
    {
        int matching = entries.Count(e => Matches(expr.Filter, e));
        return Compare(matching, expr.CompareOp!.Value, expr.Threshold!.Value);
    }

    private static bool EvaluateAbsence(
        ConditionExpression expr, List<LogEntry> entries, IReadOnlySet<string> seenServices)
    {
        // Only fire for services that were previously seen — prevents startup false-positives
        if (expr.Filter.Field == FilterField.Service &&
            !seenServices.Contains(expr.Filter.Value))
            return false;

        return !entries.Any(e => Matches(expr.Filter, e));
    }

    // ── Filter matching ───────────────────────────────────────────────────────

    internal static bool Matches(FilterPredicate filter, LogEntry entry) =>
        filter.Field switch
        {
            FilterField.Level   => filter.Op == FilterOp.Equals &&
                                   string.Equals(entry.Severity.ToString(), filter.Value,
                                       StringComparison.OrdinalIgnoreCase),
            FilterField.Message => filter.Op == FilterOp.Regex
                                   ? RegexMatch(entry.Message, filter.Value)
                                   : string.Equals(entry.Message, filter.Value,
                                       StringComparison.OrdinalIgnoreCase),
            FilterField.Service => string.Equals(ServiceResolver.GetService(entry), filter.Value,
                                       StringComparison.OrdinalIgnoreCase),
            _                   => false
        };

    private static bool RegexMatch(string input, string pattern)
    {
        try
        {
            return Regex.IsMatch(input, pattern,
                RegexOptions.None, TimeSpan.FromMilliseconds(100));
        }
        catch (RegexMatchTimeoutException) { return false; }
        catch (ArgumentException)          { return false; }
    }

    // ── Comparison ────────────────────────────────────────────────────────────

    private static bool Compare(double actual, CompareOp op, double threshold) =>
        op switch
        {
            CompareOp.Gt  => actual >  threshold,
            CompareOp.Gte => actual >= threshold,
            CompareOp.Lt  => actual <  threshold,
            CompareOp.Lte => actual <= threshold,
            CompareOp.Eq  => Math.Abs(actual - threshold) < 1e-10,
            _             => false
        };

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static string ResolveService(ConditionExpression expr) =>
        expr.Filter.Field == FilterField.Service ? expr.Filter.Value : "all";

    private static string BuildDescription(AlertRule rule, List<LogEntry> entries)
    {
        var expr = rule.Condition;
        return expr.Function switch
        {
            FunctionType.Rate when entries.Count > 0 =>
                $"Rule '{rule.Name}': {expr.Filter.Field}={expr.Filter.Value} rate " +
                $"{(double)entries.Count(e => Matches(expr.Filter, e)) / entries.Count * 100:F1}% " +
                $"{OpStr(expr.CompareOp!.Value)} {expr.Threshold * 100:F1}%",

            FunctionType.Rate =>
                $"Rule '{rule.Name}': no entries in {rule.Window.TotalSeconds}s window",

            FunctionType.Count =>
                $"Rule '{rule.Name}': {entries.Count(e => Matches(expr.Filter, e))} entries " +
                $"matching {expr.Filter.Field}~={expr.Filter.Value} " +
                $"{OpStr(expr.CompareOp!.Value)} {expr.Threshold}",

            FunctionType.Absence =>
                $"Rule '{rule.Name}': no entries for {expr.Filter.Field}={expr.Filter.Value} " +
                $"in last {rule.Window.TotalSeconds}s",

            _ => rule.Name
        };
    }

    private static string OpStr(CompareOp op) =>
        op switch { CompareOp.Gt => ">", CompareOp.Gte => ">=", CompareOp.Lt => "<",
                    CompareOp.Lte => "<=", CompareOp.Eq => "==", _ => "?" };
}
