using Calculator.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Calculator.Tests;

/// <summary>
/// <see cref="CalculatorLogging.LoggerFactory"/> is global, so the tests that set it run in
/// this collection, never at the same time as any other test.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class LoggingCollection
{
    public const string Name = "Logging";
}

/// <summary>
/// The client gets only a <see cref="ClientException"/>; the original exception, with its
/// inner exception, goes to the log.
/// </summary>
[Collection(LoggingCollection.Name)]
public sealed class ErrorHandlingTests : IDisposable
{
    private readonly FakeLogger _logger = new();
    private readonly TestLoggerFactory _loggerFactory;

    public ErrorHandlingTests()
    {
        _loggerFactory = new TestLoggerFactory(_logger);
        CalculatorLogging.LoggerFactory = _loggerFactory;
    }

    public void Dispose() => CalculatorLogging.LoggerFactory = NullLoggerFactory.Instance;

    private static ExpressionEvaluator Evaluator(string expression) => new(expression);

    private static ClientException Fails(string expression) =>
        Assert.Throws<ClientException>(() => Evaluator(expression).Evaluate());

    [Fact]
    public void A_client_exception_carries_no_inner_exception()
    {
        Assert.Null(Fails("5/0").InnerException);
        Assert.Null(Fails("99999999999999999999999999999999").InnerException);
        Assert.Null(Fails(null!).InnerException);
    }

    [Fact]
    public void An_invalid_expression_is_logged_as_information_with_the_original_exception()
    {
        Fails("2+*3");

        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Equal("Expected a number or '(' at position 3.", entry.Exception?.Message);
    }

    [Fact]
    public void A_wrapped_error_is_logged_with_its_inner_exception()
    {
        Fails("1+99999999999999999999999999999999");

        var entry = Assert.Single(_logger.Entries);
        Assert.Equal("The number is too large at position 3.", entry.Exception?.Message);
        Assert.IsType<OverflowException>(entry.Exception?.InnerException);
    }

    [Fact]
    public void A_malformed_number_is_logged_with_the_original_format_exception()
    {
        Fails("1.2.3");

        var entry = Assert.Single(_logger.Entries);
        Assert.IsType<FormatException>(entry.Exception?.InnerException);
    }

    [Fact]
    public void An_unexpected_error_is_logged_as_an_error_and_hidden_from_the_client()
    {
        var ex = Fails(null!);

        Assert.Equal("An unexpected error occurred.", ex.Message);
        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.IsType<ArgumentNullException>(entry.Exception);
    }

    [Fact]
    public void A_valid_expression_logs_nothing()
    {
        Evaluator("1+2").Evaluate();
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public void A_second_call_returns_the_cached_value()
    {
        var evaluator = Evaluator("1+2*3");

        Assert.Equal(7m, evaluator.Evaluate());
        Assert.Equal(7m, evaluator.Evaluate());
    }

    [Fact]
    public void A_second_call_after_a_failure_throws_the_same_exception_and_logs_once()
    {
        var evaluator = Evaluator("(1+");

        var first = Assert.Throws<ClientException>(() => evaluator.Evaluate());
        var second = Assert.Throws<ClientException>(() => evaluator.Evaluate());

        Assert.Same(first, second);
        Assert.Single(_logger.Entries);
    }

    [Fact]
    public void Calls_from_many_threads_get_the_same_result_from_one_evaluation()
    {
        var evaluator = Evaluator("2*(3+4)/7");

        var results = new decimal[16];
        Parallel.For(0, results.Length, i => results[i] = evaluator.Evaluate());

        Assert.All(results, result => Assert.Equal(2m, result));
    }

    [Fact]
    public void The_log_category_is_the_evaluator_class()
    {
        Fails("2+*3");
        Assert.Equal("Calculator.Core.ExpressionEvaluator", Assert.Single(_loggerFactory.Categories));
    }

    [Fact]
    public void The_logger_factory_cannot_be_null()
    {
        Assert.Throws<ArgumentNullException>(() => CalculatorLogging.LoggerFactory = null!);
        Assert.Same(_loggerFactory, CalculatorLogging.LoggerFactory);
    }

    [Fact]
    public void An_arithmetic_overflow_is_logged_with_the_original_overflow_exception()
    {
        Fails("79228162514264337593543950335*2");

        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.IsType<OverflowException>(entry.Exception?.InnerException);
    }

    [Fact]
    public void The_log_entry_names_the_expression()
    {
        Fails("2+*3");
        Assert.Equal("The expression '2+*3' could not be evaluated.", Assert.Single(_logger.Entries).Message);
    }

    [Fact]
    public void A_logger_that_throws_does_not_replace_the_client_exception()
    {
        CalculatorLogging.LoggerFactory = new TestLoggerFactory(new ThrowingLogger());

        Assert.Equal("Expected a number or '(' at the end of the expression.", Fails("1+").Message);
        Assert.Equal("An unexpected error occurred.", Fails(null!).Message);
    }

    [Fact]
    public void A_logger_factory_that_throws_does_not_replace_the_client_exception()
    {
        CalculatorLogging.LoggerFactory = new ThrowingLoggerFactory();

        Assert.Equal("Expected a number or '(' at the end of the expression.", Fails("1+").Message);
        Assert.Equal("An unexpected error occurred.", Fails(null!).Message);
    }

    [Fact]
    public void A_client_exception_text_does_not_name_internal_types()
    {
        var text = Fails("1.2.3").ToString();

        Assert.DoesNotContain("ParserException", text);
        Assert.DoesNotContain("FormatException", text);
        Assert.DoesNotContain("Tokenizer", text);
    }

    [Fact]
    public void Failing_calls_from_many_threads_get_the_same_exception_and_log_once()
    {
        var evaluator = Evaluator("(1+");
        var exceptions = new Exception?[32];
        using var barrier = new Barrier(exceptions.Length);
        var threads = Enumerable.Range(0, exceptions.Length)
            .Select(i => new Thread(() =>
            {
                barrier.SignalAndWait();
                exceptions[i] = Record.Exception(() => evaluator.Evaluate());
            }))
            .ToList();

        threads.ForEach(thread => thread.Start());
        threads.ForEach(thread => thread.Join());

        var first = Assert.IsType<ClientException>(exceptions[0]);
        Assert.All(exceptions, exception => Assert.Same(first, exception));
        Assert.Single(_logger.Entries);
    }
}
