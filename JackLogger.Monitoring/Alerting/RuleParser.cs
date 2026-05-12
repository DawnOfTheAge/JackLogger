using System.Globalization;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace JackLogger.Monitoring.Alerting;

/// <summary>Deserializes the YAML alert rule DSL into <see cref="AlertRule"/> instances.</summary>
public static class RuleParser
{
    // ── YAML DTOs ─────────────────────────────────────────────────────────────

    private sealed class RulesFileDto
    {
        public List<RuleDto> Rules { get; set; } = new();
    }

    private sealed class RuleDto
    {
        public string Name      { get; set; } = string.Empty;
        public string Condition { get; set; } = string.Empty;
        public string Window    { get; set; } = "1m";
        public string Cooldown  { get; set; } = "5m";
        public string Severity  { get; set; } = "warning";
    }

    private static readonly IDeserializer Deserializer = new DeserializerBuilder()
        .WithNamingConvention(UnderscoredNamingConvention.Instance)
        .IgnoreUnmatchedProperties()
        .Build();

    // ── Public API ────────────────────────────────────────────────────────────

    public static List<AlertRule> ParseYaml(string yaml)
    {
        var file = Deserializer.Deserialize<RulesFileDto>(yaml);
        return file.Rules.Select(dto => new AlertRule
        {
            Name      = dto.Name,
            Condition = ConditionParser.Parse(dto.Condition),
            Window    = ParseDuration(dto.Window),
            Cooldown  = ParseDuration(dto.Cooldown),
            Severity  = dto.Severity
        }).ToList();
    }

    // ── Duration parser: 30s | 2m | 1h | 1d ──────────────────────────────────

    public static TimeSpan ParseDuration(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return TimeSpan.FromMinutes(1);
        s = s.Trim();
        if (s.EndsWith('d')) return TimeSpan.FromDays   (ParseNum(s));
        if (s.EndsWith('h')) return TimeSpan.FromHours  (ParseNum(s));
        if (s.EndsWith('m')) return TimeSpan.FromMinutes(ParseNum(s));
        if (s.EndsWith('s')) return TimeSpan.FromSeconds(ParseNum(s));
        return TimeSpan.FromMinutes(ParseNum(s));
    }

    private static double ParseNum(string s) =>
        double.Parse(s[..^1], CultureInfo.InvariantCulture);
}
