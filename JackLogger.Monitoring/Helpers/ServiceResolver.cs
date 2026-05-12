using JackLoggerClient;

namespace JackLogger.Monitoring.Helpers;

/// <summary>
/// Extracts a stable service identifier from a <see cref="LogEntry"/>.
/// Checks Tags for "service:X" or "service=X" before falling back to Source.
/// </summary>
public static class ServiceResolver
{
    public static string GetService(LogEntry entry)
    {
        foreach (var tag in entry.Tags)
        {
            if (tag.StartsWith("service:", StringComparison.OrdinalIgnoreCase))
                return tag[8..].Trim();
            if (tag.StartsWith("service=", StringComparison.OrdinalIgnoreCase))
                return tag[8..].Trim();
        }
        return string.IsNullOrWhiteSpace(entry.Source) ? "unknown" : entry.Source;
    }
}
