using static Calculator.Tests.TestHelpers;

namespace Calculator.Tests;

public class NumberTests
{
    [Theory]
    [InlineData("0", "0")]
    [InlineData("7", "7")]
    [InlineData("123456", "123456")]
    [InlineData("007", "7")]
    [InlineData("3.14", "3.14")]
    [InlineData(".2", "0.2")]
    [InlineData("5.", "5")]
    [InlineData("0.000001", "0.000001")]
    public void Valid_numbers_are_read(string expression, string expected)
    {
        Assert.Equal(D(expected), Evaluate(expression));
    }

    [Fact]
    public void Decimal_arithmetic_is_exact()
    {
        Assert.Equal(D("0.3"), Evaluate("0.1+0.2"));
    }

    [Theory]
    [InlineData("4+.2", "4.2")]
    [InlineData("5.+1", "6")]
    [InlineData(".5*.5", "0.25")]
    public void Numbers_without_digits_on_one_side_of_the_point_work_in_expressions(string expression, string expected)
    {
        Assert.Equal(D(expected), Evaluate(expression));
    }

    [Theory]
    [InlineData("1.2.3", 0, "1.2.3")]
    [InlineData("1..2", 0, "1..2")]
    [InlineData("2+3.4.5", 2, "3.4.5")]
    public void More_than_one_decimal_point_is_an_error(string expression, int numberStart, string number)
    {
        // The position is the start of the malformed number.
        var ex = Fails(expression);
        Assert.Equal(numberStart, ex.Position);
        Assert.Equal($"Invalid number '{number}' at position {numberStart + 1}.", ex.Message);
    }

    [Theory]
    [InlineData(".", 0)]
    [InlineData("2+.", 2)]
    [InlineData(".+2", 0)]
    public void A_decimal_point_without_digits_is_an_error(string expression, int expectedPosition)
    {
        var ex = Fails(expression);
        Assert.Equal(expectedPosition, ex.Position);
        Assert.StartsWith("Invalid number '.'", ex.Message);
    }

    [Theory]
    [InlineData("de-DE")] // uses ',' as the decimal separator
    [InlineData("fr-FR")]
    [InlineData("he-IL")]
    public void The_decimal_point_is_always_a_dot_whatever_the_system_language(string culture)
    {
        WithCulture(culture, () =>
        {
            Assert.Equal(D("1.5"), Evaluate("1.5"));
            Fails("1,5");
        });
    }
}
