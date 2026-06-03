using GnarShredder.Services.Logging;
using GnarShredder.Models.Console;

namespace GnarShredder.Services.Logging;

public static class ConsoleLoggerExtensions
{
    /// <summary>
    /// Shortcut for LogInfo with system source.
    /// </summary>
    public static void LogInfo(this ConsoleLogger logger, string content)
    {
        logger?.LogInfo(content, LogSource.System);
    }

    /// <summary>
    /// Shortcut for LogError with system source.
    /// </summary>
    public static void LogError(this ConsoleLogger logger, string content)
    {
        logger?.LogError(content, LogSource.System);
    }
}