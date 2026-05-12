using MEL = Microsoft.Extensions.Logging;

namespace JackLoggerClient;

/// <summary>
/// An <see cref="MEL.ILogger"/> implementation that routes messages through the
/// JackLoggerClient transmission pipeline. Map Microsoft log levels to <see cref="LogLevel"/> 1-to-1.
/// </summary>
public sealed class JackLoggerClientLogger : MEL.ILogger
{
    private readonly string _categoryName;

    /// <summary>Initialises a new instance with the given category name.</summary>
    /// <param name="categoryName">Typically the fully-qualified type name of the caller.</param>
    public JackLoggerClientLogger(string categoryName) => _categoryName = categoryName;

    /// <inheritdoc/>
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    /// <inheritdoc/>
    public bool IsEnabled(MEL.LogLevel logLevel) =>
        logLevel != MEL.LogLevel.None && MapLevel(logLevel) >= JackLoggerClientConfig.MinLevel;

    /// <inheritdoc/>
    public void Log<TState>(
        MEL.LogLevel logLevel,
        MEL.EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel)) return;

        var message = formatter(state, exception);
        if (exception is not null)
            message += Environment.NewLine + exception;

        var entry = new LogEntry
        {
            Severity  = MapLevel(logLevel),
            Timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff"),
            Source    = _categoryName,
            Method    = string.Empty,
            Line      = 0,
            Message   = message,
            Tags      = Array.Empty<string>()
        };

        JackLoggerClientSender.Enqueue(entry);
    }

    // -------------------------------------------------------------------------

    private static LogLevel MapLevel(MEL.LogLevel level) => level switch
    {
        MEL.LogLevel.Trace       => LogLevel.Trace,
        MEL.LogLevel.Debug       => LogLevel.Debug,
        MEL.LogLevel.Information => LogLevel.Information,
        MEL.LogLevel.Warning     => LogLevel.Warning,
        MEL.LogLevel.Error       => LogLevel.Error,
        MEL.LogLevel.Critical    => LogLevel.Critical,
        _                        => LogLevel.Information
    };
}
