using System.IO;
using System.Text.Json;
using JackLogger.Monitoring.Alerting;
using JackLogger.Monitoring.Engine;
using JackLogger.Monitoring.Models;
using JackLoggerClient;

namespace JackLogger.Services;

/// <summary>
/// Wraps <see cref="MonitoringEngine"/> with persistence and WPF-facing events.
/// Loads alert rules from %APPDATA%\JackLogger\rules.yaml (copies default if absent).
/// Appends fired alerts as JSON lines to %APPDATA%\JackLogger\alerts.jsonl.
/// </summary>
public sealed class MonitoringService : IDisposable
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = false,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    private readonly string           _rulesPath;
    private readonly string           _alertsPath;
    private MonitoringEngine?         _engine;
    private bool                      _disposed;

    /// <summary>Raised on a thread-pool thread when an alert passes correlation.</summary>
    public event Action<AlertRecord>? AlertEmitted;

    public MonitoringService()
    {
        var dir     = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "JackLogger");
        Directory.CreateDirectory(dir);
        _rulesPath  = Path.Combine(dir, "rules.yaml");
        _alertsPath = Path.Combine(dir, "alerts.jsonl");
    }

    /// <summary>Path to the active rules.yaml file.</summary>
    public string RulesFilePath => _rulesPath;

    /// <summary>Ensures rules.yaml and RULES_GUIDE.md exist in AppData. Safe to call multiple times.</summary>
    public void EnsureFiles() => EnsureRulesFile();

    /// <summary>Reloads rules from disk and restarts the engine. Call after the user saves edits.</summary>
    public void ReloadRules() => Start();

    /// <summary>Starts the engine. Safe to call multiple times (restarts engine).</summary>
    public void Start()
    {
        Stop();
        EnsureRulesFile();

        List<AlertRule> rules;
        try
        {
            var yaml = File.ReadAllText(_rulesPath);
            rules    = RuleParser.ParseYaml(yaml);
        }
        catch
        {
            rules = new List<AlertRule>(); // start with no rules on parse error
        }

        _engine              = new MonitoringEngine(rules);
        _engine.AlertEmitted += OnAlert;
    }

    public void Stop()
    {
        if (_engine is not null)
        {
            _engine.AlertEmitted -= OnAlert;
            _engine.Dispose();
            _engine = null;
        }
    }

    /// <summary>Feed a new log entry into the monitoring engine.</summary>
    public void FeedEntry(LogEntry entry) => _engine?.FeedEntry(entry);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
    }

    // ── Internal ──────────────────────────────────────────────────────────────

    private void OnAlert(AlertRecord alert)
    {
        // Persist
        try
        {
            var line = JsonSerializer.Serialize(alert, JsonOpts);
            File.AppendAllText(_alertsPath, line + Environment.NewLine);
        }
        catch { /* non-critical */ }

        AlertEmitted?.Invoke(alert);
    }

    private void EnsureRulesFile()
    {
        if (!File.Exists(_rulesPath))
        {
            var defaultPath = Path.Combine(AppContext.BaseDirectory, "Resources", "rules.yaml");
            if (File.Exists(defaultPath))
                File.Copy(defaultPath, _rulesPath);
            else
                File.WriteAllText(_rulesPath,
                    "rules:\n  # Add your alert rules here.\n  # See RULES_GUIDE.md for DSL syntax.\n");
        }

        // Copy the guide alongside rules.yaml so it's easy to find
        var guideDir  = Path.GetDirectoryName(_rulesPath)!;
        var guideDest = Path.Combine(guideDir, "RULES_GUIDE.md");
        if (!File.Exists(guideDest))
        {
            var guideSrc = Path.Combine(AppContext.BaseDirectory, "Resources", "RULES_GUIDE.md");
            if (File.Exists(guideSrc))
                File.Copy(guideSrc, guideDest);
        }
    }
}
