using Calculator.Core;
using static Calculator.Tests.TestHelpers;

namespace Calculator.Tests;

public class ResultFormatterTests
{
    [Theory]
    [InlineData("0.125", 2, "0.13")]   // half away from zero; banker's rounding would give 0.12
    [InlineData("0.135", 2, "0.14")]
    [InlineData("-0.125", 2, "-0.13")]
    [InlineData("2.5", 0, "3")]        // banker's rounding would give 2
    [InlineData("3.5", 0, "4")]
    [InlineData("-2.5", 0, "-3")]
    [InlineData("1.23456", 3, "1.235")]
    [InlineData("1.23449", 3, "1.234")]
    public void Rounding_is_half_away_from_zero(string value, int places, string expected)
    {
        Assert.Equal(expected, ResultFormatter.Format(D(value), places));
    }

    [Theory]
    [InlineData("2.30", "2.3")]
    [InlineData("5.000", "5")]
    [InlineData("100", "100")]
    [InlineData("0.10", "0.1")]
    public void Trailing_zeros_are_dropped(string value, string expected)
    {
        Assert.Equal(expected, ResultFormatter.Format(D(value)));
    }

    [Fact]
    public void One_third_times_three_is_shown_as_1()
    {
        var result = Evaluate("1/3*3");
        Assert.Equal(D("0.9999999999999999999999999999"), result); // the exact decimal result
        Assert.Equal("1", ResultFormatter.Format(result));            // what the user sees
    }

    [Fact]
    public void The_default_precision_is_10_decimal_places()
    {
        Assert.Equal(10, ResultFormatter.DefaultDecimalPlaces);
        Assert.Equal("0.3333333333", ResultFormatter.Format(Evaluate("1/3")));
    }

    [Fact]
    public void Precision_can_go_up_to_20_decimal_places()
    {
        var third = Evaluate("1/3");
        Assert.Equal("0.33333333333333333333", ResultFormatter.Format(third, 20));
        Assert.Equal("0", ResultFormatter.Format(third, 0));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(21)]
    public void Precision_outside_0_to_20_is_rejected(int places)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ResultFormatter.Format(1m, places));
        Assert.Throws<ArgumentOutOfRangeException>(() => ResultFormatter.Round(1m, places));
    }

    [Fact]
    public void A_tiny_negative_number_rounded_to_zero_is_shown_as_0_not_minus_0()
    {
        Assert.Equal("0", ResultFormatter.Format(D("-0.001"), 2));
    }

    [Theory]
    [InlineData("-3.5", "-3.5")]
    [InlineData("79228162514264337593543950335", "79228162514264337593543950335")]
    [InlineData("1234567.89", "1234567.89")]
    public void Large_and_negative_numbers_are_shown_in_full_without_group_separators(string value, string expected)
    {
        Assert.Equal(expected, ResultFormatter.Format(D(value)));
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    [InlineData("he-IL")]
    public void The_decimal_point_is_always_a_dot_whatever_the_system_language(string culture)
    {
        WithCulture(culture, () => Assert.Equal("1234.5", ResultFormatter.Format(D("1234.5"))));
    }

    [Theory]
    [InlineData("0.999", 2, "1")]
    [InlineData("9.995", 2, "10")]
    [InlineData("-9.995", 2, "-10")]
    [InlineData("0.5", 0, "1")]
    [InlineData("-0.5", 0, "-1")]
    [InlineData("0.000000000000000000005", 20, "0.00000000000000000001")]
    [InlineData("0.000000000000000000004", 20, "0")]
    [InlineData("-79228162514264337593543950335", 20, "-79228162514264337593543950335")]
    public void Rounding_carries_and_boundary_precisions(string value, int places, string expected)
    {
        Assert.Equal(expected, ResultFormatter.Format(D(value), places));
    }

    [Fact]
    public void Round_returns_the_rounded_value()
    {
        Assert.Equal(0.13m, ResultFormatter.Round(0.125m, 2));
        Assert.Equal(-3m, ResultFormatter.Round(-2.5m, 0));
        Assert.Equal(1.5m, ResultFormatter.Round(1.5m, 20));
    }

    [Theory]
    [InlineData("-0")]
    [InlineData("0*-1")]
    [InlineData("-0.0")]
    [InlineData("0/-5")]
    [InlineData("-(1-1)")]
    public void A_negative_zero_result_is_shown_as_0(string expression)
    {
        Assert.Equal("0", ResultFormatter.Format(Evaluate(expression)));
        Assert.Equal("0", ResultFormatter.Format(Evaluate(expression), 0));
    }
}
