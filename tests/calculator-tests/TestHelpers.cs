using System.Globalization;
using Calculator.Core;
using Microsoft.Extensions.Logging;

namespace Calculator.Tests;

internal static class TestHelpers
{
    /// <summary>Evaluates with a new evaluator, one per expression, as the GUI does.</summary>
    public static decimal Evaluate(string expression) =>
        new ExpressionEvaluator(expression).Evaluate();

    /// <summary>Evaluates an invalid expression and returns the exception the client gets.</summary>
    public static ClientException Fails(string expression) =>
        Assert.Throws<ClientException>(() => Evaluate(expression));

    /// <summary>
    /// Parses an expected value written as text. xUnit attributes can't hold <see cref="decimal"/>,
    /// and going through <see cref="double"/> would lose exactness (0.1 isn't exact in double).
    /// </summary>
    public static decimal D(string value) => decimal.Parse(value, NumberStyles.Number, CultureInfo.InvariantCulture);

    /// <summary>Runs <paramref name="action"/> with a different current culture, then restores it.</summary>
    public static void WithCulture(string cultureName, Action action)
    {
        var original = CultureInfo.CurrentCulture;
        var originalUi = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(cultureName);
            CultureInfo.CurrentUICulture = new CultureInfo(cultureName);
            action();
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
            CultureInfo.CurrentUICulture = originalUi;
        }
    }
}

/// <summary>
/// Hands out one given logger for every category, and records the categories asked for.
/// Set as <see cref="CalculatorLogging.LoggerFactory"/> by the logging tests.
/// </summary>
internal sealed class TestLoggerFactory(ILogger logger) : ILoggerFactory
{
    public List<string> Categories { get; } = [];

    public ILogger CreateLogger(string categoryName)
    {
        lock (Categories)
        {
            Categories.Add(categoryName);
        }
        return logger;
    }

    public void AddProvider(ILoggerProvider provider)
    {
    }

    public void Dispose()
    {
    }
}

/// <summary>A factory that fails to create a logger, like a broken logging setup.</summary>
internal sealed class ThrowingLoggerFactory : ILoggerFactory
{
    public ILogger CreateLogger(string categoryName) => throw new InvalidOperationException("Logging is broken.");

    public void AddProvider(ILoggerProvider provider)
    {
    }

    public void Dispose()
    {
    }
}

/// <summary>A logger that keeps every entry, so tests can check what was logged.</summary>
internal sealed class FakeLogger : ILogger
{
    public List<(LogLevel Level, Exception? Exception, string Message)> Entries { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        Entries.Add((logLevel, exception, formatter(state, exception)));
    }
}

/// <summary>A logger whose every call fails, like a locked or full log file.</summary>
internal sealed class ThrowingLogger : ILogger
{
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        throw new IOException("The log file is locked.");
    }
}
