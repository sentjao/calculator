using static Calculator.Tests.TestHelpers;

namespace Calculator.Tests;

/// <summary>Operators of equal precedence are applied left to right.</summary>
public class AssociativityTests
{
    [Theory]
    [InlineData("8-3-2", "3")]       // (8-3)-2, not 8-(3-2) = 7
    [InlineData("10-5+2", "7")]      // (10-5)+2, not 10-(5+2) = 3
    [InlineData("1-1-1-1", "-2")]
    public void Addition_and_subtraction_go_left_to_right(string expression, string expected)
    {
        Assert.Equal(D(expected), Evaluate(expression));
    }

    [Theory]
    [InlineData("8/4/2", "1")]       // (8/4)/2, not 8/(4/2) = 4
    [InlineData("12/3*2", "8")]      // (12/3)*2, not 12/(3*2) = 2
    [InlineData("100/10/5/2", "1")]
    public void Multiplication_and_division_go_left_to_right(string expression, string expected)
    {
        Assert.Equal(D(expected), Evaluate(expression));
    }
}
