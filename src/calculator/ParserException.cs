namespace Calculator.Core;

/// <summary>
/// An error found while evaluating an expression: invalid syntax, a malformed number,
/// division by zero, or a number or result too large for <see cref="decimal"/>.
/// Internal: it never leaves <see cref="ExpressionEvaluator.Evaluate"/>, which logs it and
/// throws a <see cref="ClientException"/> instead.
/// </summary>
internal sealed class ParserException(string reason, int position, Exception? innerException = null)
    : Exception(reason, innerException)
{
    /// <summary>What went wrong, without the position, for example <c>Expected ')'</c>.</summary>
    public string Reason { get; } = reason;

    /// <summary>
    /// Zero-based index in the expression where the problem was found.
    /// Equal to the expression's length when the expression ends too early.
    /// </summary>
    public int Position { get; } = position;

    /// <summary>The reason with the one-based position, so logs always show where it happened.</summary>
    public override string Message => $"{Reason} at position {Position + 1}.";
}
