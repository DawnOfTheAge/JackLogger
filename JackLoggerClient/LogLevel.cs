namespace JackLoggerClient;

/// <summary>Log severity levels, ordered from least to most severe.</summary>
public enum LogLevel
{
    /// <summary>Extremely detailed diagnostic information.</summary>
    Trace       = 0,
    /// <summary>Debugging information for development.</summary>
    Debug       = 1,
    /// <summary>General informational messages.</summary>
    Information = 2,
    /// <summary>Potentially harmful situations.</summary>
    Warning     = 3,
    /// <summary>Error events that might still allow continued operation.</summary>
    Error       = 4,
    /// <summary>Severe errors causing premature termination.</summary>
    Critical    = 5
}
