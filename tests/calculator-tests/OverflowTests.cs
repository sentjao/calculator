using static Calculator.Tests.TestHelpers;

namespace Calculator.Tests;

public class OverflowTests
{
    // decimal.MaxValue = 79228162514264337593543950335 (29 digits)
    private const string Max = "79228162514264337593543950335";

    [Fact]
    public void The_largest_decimal_can_be_read()
    {
        Assert.Equal(decimal.MaxValue, Evaluate(Max));
        Assert.Equal(decimal.MinValue, Evaluate("-" + Max));
    }

    [Theory]
    [InlineData("79228162514264337593543950336", 0)]          // decimal.MaxValue + 1
    [InlineData("99999999999999999999999999999999", 0)]       // 32 digits
    [InlineData("1+99999999999999999999999999999999", 2)]
    public void A_number_too_large_to_read_is_an_overflow(string expression, int numberIndex)
    {
        var ex = Fails(expression);
        Assert.Equal(numberIndex, ex.Position);
        Assert.Equal($"The number is too large at position {numberIndex + 1}.", ex.Message);
    }

    [Theory]
    [InlineData(Max + "+1")]
    [InlineData("-" + Max + "-1")]
    [InlineData(Max + "*2")]
    [InlineData(Max + "/0.5")]
    [InlineData("(" + Max + "+" + Max + ")/2")] // intermediate result overflows, even if the final one wouldn't
    public void A_result_too_large_is_an_overflow(string expression)
    {
        Assert.StartsWith("The result is too large at position", Fails(expression).Message);
    }

    [Fact]
    public void Results_close_to_the_limit_still_work()
    {
        Assert.Equal(decimal.MaxValue, Evaluate(Max + "-1+1"));
        Assert.Equal(decimal.MaxValue, Evaluate(Max + "*1"));
        Assert.Equal(decimal.MaxValue, Evaluate(Max + "/1"));
    }

    [Fact]
    public void A_number_with_too_many_decimal_places_is_rounded_not_rejected()
    {
        // decimal keeps 28-29 significant digits; extra fraction digits are rounded away.
        var result = Evaluate("0.12345678901234567890123456789012345");
        Assert.Equal(D("0.1234567890123456789012345679"), result);
    }

    [Theory]
    [InlineData(Max + "+1", 29)]
    [InlineData("1+" + Max + "*2", 31)]
    [InlineData("-" + Max + "-1", 30)]
    public void A_result_too_large_is_reported_at_the_operator(string expression, int operatorIndex)
    {
        var ex = Fails(expression);
        Assert.Equal(operatorIndex, ex.Position);
        Assert.Equal($"The result is too large at position {operatorIndex + 1}.", ex.Message);
    }

    [Fact]
    public void A_fraction_that_rounds_within_range_is_accepted()
    {
        Assert.Equal(decimal.MaxValue, Evaluate(Max + ".4"));
    }

    [Fact]
    public void A_fraction_that_rounds_out_of_range_is_too_large()
    {
        Assert.Equal("The number is too large at position 1.", Fails(Max + ".5").Message);
    }
}
