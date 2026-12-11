namespace Calculator.Core;

/// <summary>
/// The only exception <see cref="ExpressionEvaluator.Evaluate"/> throws. It holds just the
/// text to show to the user and the position of the problem: no inner exception, no internal
/// types or messages. Its stack trace starts where the evaluator's handler throws it.
/// </summary>
public sealed class ClientException(string message, int? position = null) : Exception(message)
{
    /// <summary>
    /// Zero-based index in the expression where the problem was found, or null when the error
    /// isn't about a place in the expression (an unexpected error). It can equal the
    /// expression's length, when the expression ends too early, and is 0 for an empty
    /// expression, so check it before indexing the expression with it.
    /// </summary>
    public int? Position { get; } = position;
}
