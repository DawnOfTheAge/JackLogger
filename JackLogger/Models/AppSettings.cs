namespace JackLogger.Models;

/// <summary>Persistent application settings stored in %APPDATA%\JackLogger\settings.json.</summary>
public class AppSettings
{
    /// <summary>TCP port the listener binds to. Default is 5170.</summary>
    public int ListenerPort { get; set; } = 5170;

    /// <summary>UI theme. One of: Light, Dark, System. Default is System.</summary>
    public string Theme { get; set; } = "System";

    /// <summary>Whether received log entries should also be written to a file. Default is false.</summary>
    public bool LogToFile { get; set; } = false;

    /// <summary>Maps <see cref="JackLoggerClient.LogLevel"/> name to hex color string (e.g. "#FF0000").</summary>
    public Dictionary<string, string> LevelColors { get; set; } = new()
    {
        ["Trace"]       = "#506070",
        ["Debug"]       = "#0090E0",
        ["Information"] = "#00A878",
        ["Warning"]     = "#E08000",
        ["Error"]       = "#E03030",
        ["Critical"]    = "#C01040"
    };
}
