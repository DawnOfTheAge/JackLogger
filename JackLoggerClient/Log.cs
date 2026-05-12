using System.Runtime.CompilerServices;

namespace JackLoggerClient;

/// <summary>
/// Static entry point for JackLoggerClient. Provides one method per severity level.
/// Caller information (<paramref name="filePath"/>, <paramref name="memberName"/>,
/// <paramref name="lineNumber"/>) is captured automatically by the compiler via
/// <see cref="CallerFilePathAttribute"/>, <see cref="CallerMemberNameAttribute"/>,
/// and <see cref="CallerLineNumberAttribute"/>.
/// </summary>
public static class Log
{
    /// <summary>Logs a <see cref="LogLevel.Trace"/> message.</summary>
    /// <param name="message">Message text.</param>
    /// <param name="tags">Optional tags for categorisation.</param>
    /// <param name="filePath">Auto-populated by compiler.</param>
    /// <param name="memberName">Auto-populated by compiler.</param>
    /// <param name="lineNumber">Auto-populated by compiler.</param>
    public static void Trace(
        string message,
        string[]? tags = null,
        [CallerFilePath]   string filePath   = "",
        [CallerMemberName] string memberName = "",
        [CallerLineNumber] int    lineNumber = 0)
        => Write(LogLevel.Trace, message, tags, filePath, memberName, lineNumber);

    /// <summary>Logs a <see cref="LogLevel.Debug"/> message.</summary>
    public static void Debug(
        string message,
        string[]? tags = null,
        [CallerFilePath]   string filePath   = "",
        [CallerMemberName] string memberName = "",
        [CallerLineNumber] int    lineNumber = 0)
        => Write(LogLevel.Debug, message, tags, filePath, memberName, lineNumber);

    /// <summary>Logs an <see cref="LogLevel.Information"/> message.</summary>
    public static void Information(
        string message,
        string[]? tags = null,
        [CallerFilePath]   string filePath   = "",
        [CallerMemberName] string memberName = "",
        [CallerLineNumber] int    lineNumber = 0)
        => Write(LogLevel.Information, message, tags, filePath, memberName, lineNumber);

    /// <summary>Logs a <see cref="LogLevel.Warning"/> message.</summary>
    public static void Warning(
        string message,
        string[]? tags = null,
        [CallerFilePath]   string filePath   = "",
        [CallerMemberName] string memberName = "",
        [CallerLineNumber] int    lineNumber = 0)
        => Write(LogLevel.Warning, message, tags, filePath, memberName, lineNumber);

    /// <summary>Logs an <see cref="LogLevel.Error"/> message.</summary>
    public static void Error(
        string message,
        string[]? tags = null,
        [CallerFilePath]   string filePath   = "",
        [CallerMemberName] string memberName = "",
        [CallerLineNumber] int    lineNumber = 0)
        => Write(LogLevel.Error, message, tags, filePath, memberName, lineNumber);

    /// <summary>Logs a <see cref="LogLevel.Critical"/> message.</summary>
    public static void Critical(
        string message,
        string[]? tags = null,
        [CallerFilePath]   string filePath   = "",
        [CallerMemberName] string memberName = "",
        [CallerLineNumber] int    lineNumber = 0)
        => Write(LogLevel.Critical, message, tags, filePath, memberName, lineNumber);

    // -------------------------------------------------------------------------

    private static void Write(
        LogLevel level,
        string   message,
        string[]? tags,
        string   filePath,
        string   memberName,
        int      lineNumber)
    {
        if (level < JackLoggerClientConfig.MinLevel) return;

        var entry = new LogEntry
        {
            Severity  = level,
            Timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff"),
            Source    = Path.GetFileName(filePath),
            Method    = memberName,
            Line      = lineNumber,
            Message   = message,
            Tags      = tags ?? Array.Empty<string>()
        };

        JackLoggerClientSender.Enqueue(entry);
    }
}
