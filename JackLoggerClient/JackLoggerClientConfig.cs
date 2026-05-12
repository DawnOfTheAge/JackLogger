namespace JackLoggerClient;

/// <summary>
/// Runtime configuration for the JackLoggerClient TCP transmitter.
/// On first use, settings are automatically loaded from <c>jackloggerclient.json</c>
/// in the application's base directory (if the file exists).
/// </summary>
public static class JackLoggerClientConfig
{
    /// <summary>TCP host to send log entries to. Default is 127.0.0.1.</summary>
    public static string Host { get; set; } = "127.0.0.1";

    /// <summary>TCP port to send log entries to. Default is 5170.</summary>
    public static int Port { get; set; } = 5170;

    /// <summary>Minimum log level to transmit. Entries below this level are discarded. Default is Trace.</summary>
    public static LogLevel MinLevel { get; set; } = LogLevel.Trace;

    static JackLoggerClientConfig()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "jackloggerclient.json");
        TryLoadFromFile(path);
    }

    /// <summary>
    /// Loads configuration from the specified JSON file.
    /// The file may contain any subset of: <c>host</c>, <c>port</c>, <c>minLevel</c>.
    /// </summary>
    /// <param name="path">Full path to the JSON configuration file.</param>
    /// <returns><c>true</c> if the file was found and parsed successfully; otherwise <c>false</c>.</returns>
    public static bool TryLoadFromFile(string path)
    {
        try
        {
            if (!File.Exists(path)) return false;

            var json = File.ReadAllText(path);
            var doc  = System.Text.Json.JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (root.TryGetProperty("host", out var host) &&
                host.ValueKind == System.Text.Json.JsonValueKind.String)
                Host = host.GetString()!;

            if (root.TryGetProperty("port", out var port) &&
                port.TryGetInt32(out var portVal) &&
                portVal is >= 1 and <= 65535)
                Port = portVal;

            if (root.TryGetProperty("minLevel", out var level) &&
                level.ValueKind == System.Text.Json.JsonValueKind.String &&
                Enum.TryParse<LogLevel>(level.GetString(), ignoreCase: true, out var lvl))
                MinLevel = lvl;

            return true;
        }
        catch
        {
            return false;
        }
    }
}
