namespace Calculator.Core;

internal enum TokenKind
{
    Number,
    Plus,
    Minus,
    Multiply,
    Divide,
    LeftParen,
    RightParen,
    End,
}

/// <summary>One piece of an expression.</summary>
/// <param name="Kind">What the token is.</param>
/// <param name="Position">Zero-based index of the token's first character in the expression.</param>
/// <param name="Value">The number's value, for <see cref="TokenKind.Number"/> tokens only.</param>
internal readonly record struct Token(TokenKind Kind, int Position, decimal Value = 0m);
