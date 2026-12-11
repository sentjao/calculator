using System.Globalization;

namespace Calculator.Core;

/// <summary>Rounds a result to a chosen number of decimal places and turns it into display text.</summary>
public static class ResultFormatter
{
    public const int MinDecimalPlaces = 0;
    public const int MaxDecimalPlaces = 20;
    public const int DefaultDecimalPlaces = 10;

    // "0." followed by one optional digit per allowed decimal place: no trailing zeros, no exponent.
    private static readonly string Pattern = "0." + new string('#', MaxDecimalPlaces);

    /// <summary>Rounds half away from zero: 0.125 becomes 0.13 at 2 places.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="decimalPlaces"/> is outside 0 to 20.</exception>
    public static decimal Round(decimal value, int decimalPlaces)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(decimalPlaces, MinDecimalPlaces);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(decimalPlaces, MaxDecimalPlaces);

        return Math.Round(value, decimalPlaces, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Rounds the value and formats it with '.' as the decimal point, whatever the system
    /// language, and without trailing zeros: 2.30 is shown as "2.3".
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="decimalPlaces"/> is outside 0 to 20.</exception>
    public static string Format(decimal value, int decimalPlaces = DefaultDecimalPlaces)
    {
        // decimal never formats as "-0" (unlike double), so a tiny negative number rounded to
        // zero is shown as plain "0" without special handling.
        return Round(value, decimalPlaces).ToString(Pattern, CultureInfo.InvariantCulture);
    }
}
