namespace JackLogger.Monitoring.Alerting;

public enum FunctionType { Rate, Count, Absence }

public enum FilterField { Level, Message, Service }

public enum FilterOp { Equals, Regex }

public enum CompareOp { Gt, Gte, Lt, Lte, Eq }

public sealed class FilterPredicate
{
    public FilterField Field { get; init; }
    public FilterOp    Op    { get; init; }
    public string      Value { get; init; } = string.Empty;
}

/// <summary>Parsed condition AST from the YAML rule DSL.</summary>
public sealed class ConditionExpression
{
    public FunctionType     Function  { get; init; }
    public FilterPredicate  Filter    { get; init; } = null!;

    /// <summary>Comparison operator — only set for Rate and Count functions.</summary>
    public CompareOp? CompareOp { get; init; }

    /// <summary>Numeric threshold (already converted from % to decimal) — only for Rate/Count.</summary>
    public double? Threshold { get; init; }
}
