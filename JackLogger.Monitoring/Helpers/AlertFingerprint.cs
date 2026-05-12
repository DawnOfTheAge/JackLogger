using System.Security.Cryptography;
using System.Text;

namespace JackLogger.Monitoring.Helpers;

/// <summary>Produces a stable deduplication fingerprint for an alert.</summary>
public static class AlertFingerprint
{
    /// <summary>Returns the first 16 hex chars of SHA-256(type|service|ruleOrMetric|severity).</summary>
    public static string Compute(string alertType, string service, string ruleOrMetric, string severity)
    {
        var input = $"{alertType}|{service}|{ruleOrMetric}|{severity}";
        var hash  = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(hash)[..16].ToLowerInvariant();
    }
}
