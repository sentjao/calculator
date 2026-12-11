using static Calculator.Tests.TestHelpers;

namespace Calculator.Tests;

public class DivisionByZeroTests
{
    [Theory]
    [InlineData("5/0", 1)]
    [InlineData("0/0", 1)]
    [InlineData("5/0.0", 1)]
    [InlineData("5/.0", 1)]
    [InlineData("5/-0", 1)]
    [InlineData("1+5/0", 3)]
    public void Dividing_by_a_zero_number_is_an_error(string expression, int operatorIndex)
    {
        var ex = Fails(expression);
        Assert.Equal(operatorIndex, ex.Position);
        Assert.Equal($"Division by zero at position {operatorIndex + 1}.", ex.Message);
    }

    [Theory]
    [InlineData("5/(2-2)")]
    [InlineData("5/(1.5*0)")]
    [InlineData("5/((3-1)-2)")]
    [InlineData("1/(0.1+0.2-0.3)")] // exactly 0 in decimal (in double it would be 5.55e-17)
    [InlineData("8/4/(2-2)")]
    public void Dividing_by_a_group_that_evaluates_to_zero_is_an_error(string expression)
    {
        Assert.StartsWith("Division by zero at position", Fails(expression).Message);
    }

    [Theory]
    [InlineData("0/5", "0")]
    [InlineData("(2-2)/5", "0")]
    public void Zero_divided_by_a_number_is_fine(string expression, string expected)
    {
        Assert.Equal(D(expected), Evaluate(expression));
    }

    [Theory]
    [InlineData("5/(2-2)", 1)]
    [InlineData("8/4/(2-2)", 3)]
    [InlineData("(1+2)/(3-3)", 5)]
    [InlineData("2*(6/(1-1))", 4)]
    public void Division_by_a_zero_group_is_reported_at_the_division_sign(string expression, int operatorIndex)
    {
        var ex = Fails(expression);
        Assert.Equal(operatorIndex, ex.Position);
        Assert.Equal($"Division by zero at position {operatorIndex + 1}.", ex.Message);
    }

    [Theory]
    [InlineData("1/0.00000000000000000000000000001")]     // 29 decimal places: read as 0
    [InlineData("1/(0.0000000000000000000000000001/10)")] // the quotient is too small and becomes 0
    public void A_divisor_too_small_for_decimal_counts_as_zero(string expression)
    {
        Assert.Equal("Division by zero at position 2.", Fails(expression).Message);
    }
}
