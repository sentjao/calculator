using Calculator.Core;
using static Calculator.Tests.TestHelpers;

namespace Calculator.Tests;

public class SyntaxErrorTests
{
    [Fact]
    public void Null_is_rejected_as_an_unexpected_error()
    {
        var ex = Fails(null!);
        Assert.Equal("An unexpected error occurred.", ex.Message);
        Assert.Null(ex.Position);
    }

    [Fact]
    public void An_empty_expression_is_an_error()
    {
        var ex = Fails(string.Empty);
        Assert.Equal(0, ex.Position);
        Assert.Equal("The expression is empty.", ex.Message);
    }

    [Theory]
    [InlineData("5+", 2)]
    [InlineData("5*", 2)]
    [InlineData("-", 1)]
    [InlineData("(2+3)-", 6)]
    public void An_operator_at_the_end_is_an_error(string expression, int expectedPosition)
    {
        var ex = Fails(expression);
        Assert.Equal(expectedPosition, ex.Position);
        Assert.Contains("at the end of the expression", ex.Message);
    }

    [Theory]
    [InlineData("*5", 0)]
    [InlineData("/5", 0)]
    [InlineData("2*/3", 2)]
    [InlineData("2+*3", 2)]
    [InlineData("2**3", 2)]
    [InlineData("()", 1)]
    [InlineData("2*()", 3)]
    public void A_missing_number_is_an_error(string expression, int expectedPosition)
    {
        var ex = Fails(expression);
        Assert.Equal(expectedPosition, ex.Position);
        Assert.StartsWith("Expected a number or '('", ex.Message);
    }

    [Theory]
    [InlineData("(2+3", 4)]
    [InlineData("((2+3)", 6)]
    [InlineData("(", 1)]
    public void A_missing_closing_parenthesis_is_an_error(string expression, int expectedPosition)
    {
        var ex = Fails(expression);
        Assert.Equal(expectedPosition, ex.Position);
    }

    [Theory]
    [InlineData("2)", 1, "Unexpected ')'")]
    [InlineData("(2+3))", 5, "Unexpected ')'")]
    [InlineData(")", 0, "Expected a number or '('")]
    [InlineData("5(2)", 1, "Unexpected '('")]
    [InlineData("(2)3", 3, "Unexpected number")]
    [InlineData("(2)(3)", 3, "Unexpected '('")]
    public void Leftover_input_after_a_complete_expression_is_an_error(string expression, int expectedPosition, string expectedStart)
    {
        var ex = Fails(expression);
        Assert.Equal(expectedPosition, ex.Position);
        Assert.StartsWith(expectedStart, ex.Message);
    }

    [Theory]
    [InlineData("2 + 3", 1, ' ')]
    [InlineData("2x3", 1, 'x')]
    [InlineData("2^3", 1, '^')]
    [InlineData("2,5", 1, ',')]
    [InlineData("abc", 0, 'a')]
    [InlineData("1e5", 1, 'e')]
    [InlineData("2+3=", 3, '=')]
    public void An_unknown_character_is_an_error(string expression, int expectedPosition, char character)
    {
        var ex = Fails(expression);
        Assert.Equal(expectedPosition, ex.Position);
        Assert.Equal($"Unexpected character '{character}' at position {expectedPosition + 1}.", ex.Message);
    }

    [Fact]
    public void Error_messages_use_one_based_positions()
    {
        var ex = Fails("2+*3");
        Assert.Equal("Expected a number or '(' at position 3.", ex.Message);
    }

    [Fact]
    public void Nesting_up_to_the_limit_works()
    {
        var expression = new string('(', ExpressionEvaluator.MaxNesting) + "1" + new string(')', ExpressionEvaluator.MaxNesting);
        Assert.Equal(1m, Evaluate(expression));
    }

    [Fact]
    public void Nesting_beyond_the_limit_is_an_error_not_a_crash()
    {
        var depth = ExpressionEvaluator.MaxNesting + 1;
        var parens = new string('(', depth) + "1" + new string(')', depth);
        var signs = new string('-', depth) + "1";

        Assert.Contains("Too many nested", Fails(parens).Message);
        Assert.Contains("Too many nested", Fails(signs).Message);
    }

    [Fact]
    public void Very_deep_nesting_does_not_crash_the_process()
    {
        // Without the limit this would overflow the stack, which can't be caught.
        var expression = new string('(', 100_000) + "1" + new string(')', 100_000);
        Fails(expression);
    }

    [Theory]
    [InlineData("(2+3", 4, "Expected ')' at the end of the expression.")]
    [InlineData("((2+3)", 6, "Expected ')' at the end of the expression.")]
    [InlineData("2*(3+4", 6, "Expected ')' at the end of the expression.")]
    [InlineData("(2(3)", 2, "Expected ')' at position 3.")]
    [InlineData("(", 1, "Expected a number or '(' at the end of the expression.")]
    [InlineData("5+", 2, "Expected a number or '(' at the end of the expression.")]
    [InlineData("(2+", 3, "Expected a number or '(' at the end of the expression.")]
    public void Each_syntax_error_has_its_exact_message(string expression, int expectedPosition, string expectedMessage)
    {
        var ex = Fails(expression);
        Assert.Equal(expectedPosition, ex.Position);
        Assert.Equal(expectedMessage, ex.Message);
    }

    [Theory]
    [InlineData("5/0)", "Division by zero at position 2.")]            // evaluation reaches the division first
    [InlineData("2**3+1..2", "Invalid number '1..2' at position 6.")] // the whole string is tokenized before parsing
    public void Which_error_is_reported_when_there_are_two(string expression, string expectedMessage)
    {
        Assert.Equal(expectedMessage, Fails(expression).Message);
    }

    [Theory]
    [InlineData("\u0661+\u0662", 0, '\u0661')] // Arabic-Indic digits
    [InlineData("2\u00D73", 1, '\u00D7')]       // multiplication sign
    [InlineData("\u22122", 0, '\u2212')]        // Unicode minus sign
    public void Only_ascii_digits_and_operators_are_accepted(string expression, int expectedPosition, char character)
    {
        var ex = Fails(expression);
        Assert.Equal(expectedPosition, ex.Position);
        Assert.Equal($"Unexpected character '{character}' at position {expectedPosition + 1}.", ex.Message);
    }

    [Fact]
    public void Nesting_beyond_the_limit_is_reported_at_the_first_token_over_the_limit()
    {
        var depth = ExpressionEvaluator.MaxNesting + 1;
        var ex = Fails(new string('(', depth) + "1" + new string(')', depth));

        Assert.Equal(ExpressionEvaluator.MaxNesting, ex.Position);
        Assert.Equal(
            $"Too many nested parentheses or signs (more than {ExpressionEvaluator.MaxNesting}) at position {depth}.",
            ex.Message);
    }

    [Fact]
    public void Signs_up_to_the_limit_work()
    {
        Assert.Equal(1m, Evaluate(new string('-', ExpressionEvaluator.MaxNesting) + "1"));
    }

    [Fact]
    public void Signs_and_parentheses_count_together_towards_the_limit()
    {
        var half = ExpressionEvaluator.MaxNesting / 2;
        var atLimit = string.Concat(Enumerable.Repeat("-(", half)) + "1" + new string(')', half);

        Assert.Equal(1m, Evaluate(atLimit));
        Assert.Equal(ExpressionEvaluator.MaxNesting, Fails("-" + atLimit).Position);
    }

    [Fact]
    public void Groups_and_signs_side_by_side_do_not_add_up_to_the_nesting_limit()
    {
        // Leaving a group or a sign must lower the depth again.
        var count = ExpressionEvaluator.MaxNesting + 100;
        Assert.Equal(count, Evaluate(string.Join("+", Enumerable.Repeat("(1)", count))));
        Assert.Equal(-count, Evaluate(string.Join("+", Enumerable.Repeat("-1", count))));
        Assert.Equal(count, Evaluate(string.Join("+", Enumerable.Repeat("-(-1)", count))));
    }

    [Fact]
    public void Deep_nesting_on_a_small_stack_thread_is_an_error_not_a_crash()
    {
        // 64 KB is far below the default 1 MB; the stack check must stop the parser in time.
        var expression = new string('(', ExpressionEvaluator.MaxNesting) + "1" + new string(')', ExpressionEvaluator.MaxNesting);
        Exception? error = null;
        decimal? value = null;
        var thread = new Thread(() => error = Record.Exception(() => value = Evaluate(expression)), 64 * 1024);

        thread.Start();
        thread.Join();

        Assert.True(
            value == 1m ||
            error is ClientException,
            $"Got value {value}, error {error}");
    }
}
