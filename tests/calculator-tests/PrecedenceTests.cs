using static Calculator.Tests.TestHelpers;

namespace Calculator.Tests;

public class PrecedenceTests
{
    [Theory]
    [InlineData("2+3", "5")]
    [InlineData("7-10", "-3")]
    [InlineData("4*2.5", "10")]
    [InlineData("7/2", "3.5")]
    public void Each_operation_works_on_its_own(string expression, string expected)
    {
        Assert.Equal(D(expected), Evaluate(expression));
    }

    [Theory]
    [InlineData("2+3*4", "14")]
    [InlineData("2*3+4", "10")]
    [InlineData("10-6/2", "7")]
    [InlineData("10/2-3", "2")]
    [InlineData("1+2*3-4/2", "5")]
    [InlineData("2*3+4*5", "26")]
    public void Multiplication_and_division_come_before_addition_and_subtraction(string expression, string expected)
    {
        Assert.Equal(D(expected), Evaluate(expression));
    }

    [Theory]
    [InlineData("(2+3)*4", "20")]
    [InlineData("2*(3+4)", "14")]
    [InlineData("(10-6)/2", "2")]
    [InlineData("(2)", "2")]
    [InlineData("((2+3))", "5")]
    [InlineData("((1+2)*(3+4))", "21")]
    [InlineData("2*(3+(4-1)*2)", "18")]
    [InlineData("(1+2)*(3+4)/(5-2)", "7")]
    public void Parentheses_override_precedence(string expression, string expected)
    {
        Assert.Equal(D(expected), Evaluate(expression));
    }

    [Fact]
    public void The_worked_example_from_the_plan_gives_4()
    {
        Assert.Equal(D("4"), Evaluate("+9-2*(3-.5)"));
    }
}
