using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Calculator.Core;

/// <summary>
/// Where the library's classes get their loggers. The application sets
/// <see cref="LoggerFactory"/> once at startup; until then nothing is logged.
/// </summary>
/// <remarks>
/// Each class asks for a logger of its own type at the moment it logs, for example
/// <c>CalculatorLogging.LoggerFactory.CreateLogger&lt;ExpressionEvaluator&gt;()</c>. So every
/// log line carries the name of the class that wrote it, and no class can log under another
/// class's name. The logger isn't kept in a static field: one set before the application
/// configured logging would stay a "no logging" logger forever.
/// </remarks>
public static class CalculatorLogging
{
    private static ILoggerFactory _loggerFactory = NullLoggerFactory.Instance;

    /// <summary>The factory that creates the loggers. Default: no logging.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public static ILoggerFactory LoggerFactory
    {
        get => _loggerFactory;
        set => _loggerFactory = value ?? throw new ArgumentNullException(nameof(value));
    }
}
