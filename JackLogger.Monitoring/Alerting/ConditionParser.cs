using System.Globalization;
using System.Text.RegularExpressions;

namespace JackLogger.Monitoring.Alerting;

/// <summary>
/// Parses a condition string from the YAML alert rule DSL into a <see cref="ConditionExpression"/>.
/// Supported syntax:
///   rate(level=ERROR) &gt; 0.05        rate of matching entries vs total
///   rate(level=ERROR) &gt; 5%          same with percent notation
///   count(message~=payment_failed) &gt;= 10
///   absence(service=worker-3)
/// Filter atoms: level=X  |  message~=regex  |  service=name
/// </summary>
public static class ConditionParser
{
    private static readonly Regex AbsenceRx = new(
        @"^\s*absence\((.+)\)\s*$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex FuncRx = new(
        @"^\s*(rate|count)\((.+)\)\s*(>=|<=|==|>|<)\s*(\d+(?:\.\d+)?%?)\s*$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex FilterRx = new(
        @"^\s*(\w+)\s*(~=|=)\s*(.+?)\s*$",
        RegexOptions.Compiled);

    public static ConditionExpression Parse(string condition)
    {
        var absMatch = AbsenceRx.Match(condition);
        if (absMatch.Success)
            return new ConditionExpression
            {
                Function = FunctionType.Absence,
                Filter   = ParseFilter(absMatch.Groups[1].Value)
            };

        var funcMatch = FuncRx.Match(condition);
        if (funcMatch.Success)
        {
            var threshStr = funcMatch.Groups[4].Value;
            double threshold = threshStr.EndsWith('%')
                ? double.Parse(threshStr.TrimEnd('%'), CultureInfo.InvariantCulture) / 100.0
                : double.Parse(threshStr, CultureInfo.InvariantCulture);

            return new ConditionExpression
            {
                Function  = funcMatch.Groups[1].Value.Equals("rate", StringComparison.OrdinalIgnoreCase)
                                ? FunctionType.Rate : FunctionType.Count,
                Filter    = ParseFilter(funcMatch.Groups[2].Value),
                CompareOp = ParseOp(funcMatch.Groups[3].Value),
                Threshold = threshold
            };
        }

        throw new FormatException($"Cannot parse condition: '{condition}'");
    }

    internal static FilterPredicate ParseFilter(string filterStr)
    {
        var m = FilterRx.Match(filterStr);
        if (!m.Success)
            throw new FormatException($"Cannot parse filter predicate: '{filterStr}'");

        var field = m.Groups[1].Value.ToLowerInvariant() switch
        {
            "level"   => FilterField.Level,
            "message" => FilterField.Message,
            "service" => FilterField.Service,
            var f     => throw new FormatException($"Unknown filter field: '{f}'")
        };

        return new FilterPredicate
        {
            Field = field,
            Op    = m.Groups[2].Value == "~=" ? FilterOp.Regex : FilterOp.Equals,
            Value = m.Groups[3].Value
        };
    }

    private static CompareOp ParseOp(string op) => op switch
    {
        ">"  => CompareOp.Gt,
        ">=" => CompareOp.Gte,
        "<"  => CompareOp.Lt,
        "<=" => CompareOp.Lte,
        "==" => CompareOp.Eq,
        _    => throw new FormatException($"Unknown operator: '{op}'")
    };
}
