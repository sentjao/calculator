using static Calculator.Tests.TestHelpers;

namespace Calculator.Tests;

public class UnarySignTests
{
    [Theory]
    [InlineData("+9-5", "4")]
    [InlineData("-9+5", "-4")]
    [InlineData("-5", "-5")]
    [InlineData("+5", "5")]
    [InlineData("-.5", "-0.5")]
    public void A_sign_at_the_start_applies_to_the_first_number(string expression, string expected)
    {
        Assert.Equal(D(expected), Evaluate(expression));
    }

    [Theory]
    [InlineData("5*-3", "-15")]
    [InlineData("6/-2", "-3")]
    [InlineData("2--3", "5")]
    [InlineData("2+-3", "-1")]
    [InlineData("2-+3", "-1")]
    public void A_sign_after_an_operator_applies_to_the_next_number(string expression, string expected)
    {
        Assert.Equal(D(expected), Evaluate(expression));
    }

    [Theory]
    [InlineData("-(2+3)", "-5")]
    [InlineData("-(2+3)*4", "-20")]
    [InlineData("2*-(1+1)", "-4")]
    [InlineData("(-2)*(-3)", "6")]
    public void A_sign_before_a_group_applies_to_the_whole_group(string expression, string expected)
    {
        Assert.Equal(D(expected), Evaluate(expression));
    }

    [Theory]
    [InlineData("--5", "5")]
    [InlineData("---5", "-5")]
    [InlineData("+-5", "-5")]
    [InlineData("-+-5", "5")]
    public void Repeated_signs_combine(string expression, string expected)
    {
        Assert.Equal(D(expected), Evaluate(expression));
    }

    [Fact]
    public void A_sign_binds_tighter_than_multiplication()
    {
        // -2*3 is (-2)*3; same value as -(2*3), but the sign must not swallow the operator.
        Assert.Equal(D("-6"), Evaluate("-2*3"));
        Assert.Equal(D("1"), Evaluate("-2+3"));
    }
}
