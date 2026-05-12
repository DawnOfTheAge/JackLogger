using Microsoft.Extensions.Logging;

namespace JackLoggerClient;

/// <summary>
/// An <see cref="ILoggerProvider"/> that creates <see cref="JackLoggerClientLogger"/> instances
/// for the Microsoft.Extensions.Logging pipeline.
/// </summary>
[ProviderAlias("JackLoggerClient")]
public sealed class JackLoggerClientProvider : ILoggerProvider
{
    /// <summary>Creates a <see cref="JackLoggerClientLogger"/> for the specified category name.</summary>
    public ILogger CreateLogger(string categoryName) => new JackLoggerClientLogger(categoryName);

    /// <inheritdoc/>
    public void Dispose() { }
}

/// <summary>Extension methods for registering JackLoggerClient with the DI logging pipeline.</summary>
public static class JackLoggerClientExtensions
{
    /// <summary>
    /// Adds the <see cref="JackLoggerClientProvider"/> to the logging builder and configures
    /// the TCP target host and port.
    /// </summary>
    /// <param name="builder">The <see cref="ILoggingBuilder"/> to configure.</param>
    /// <param name="host">TCP host to send log entries to. Default is 127.0.0.1.</param>
    /// <param name="port">TCP port to send log entries to. Default is 5170.</param>
    /// <returns>The same <see cref="ILoggingBuilder"/> for chaining.</returns>
    public static ILoggingBuilder AddJackLoggerClient(
        this ILoggingBuilder builder,
        string host = "127.0.0.1",
        int    port = 5170)
    {
        JackLoggerClientConfig.Host = host;
        JackLoggerClientConfig.Port = port;
        builder.AddProvider(new JackLoggerClientProvider());
        return builder;
    }
}
