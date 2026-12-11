using System.Globalization;
using System.Text;

namespace Calculator.Core;

/// <summary>Cuts an expression string into tokens, ending with an <see cref="TokenKind.End"/> token.</summary>
internal static class Tokenizer
{
    /// <exception cref="ParserException">An unknown character, or a number that's malformed or too large.</exception>
    public static List<Token> Tokenize(string expression)
    {
        var tokens = new List<Token>();
        var number = new StringBuilder();

        for (var i = 0; i < expression.Length; i++)
        {
            var c = expression[i];

            // Digits and points are collected; the number is read when it ends.
            if (char.IsAsciiDigit(c) ||
                c == '.')
            {
                number.Append(c);
                continue;
            }

            FlushNumber(tokens, number, i - number.Length);

            var kind = c switch
            {
                '+' => TokenKind.Plus,
                '-' => TokenKind.Minus,
                '*' => TokenKind.Multiply,
                '/' => TokenKind.Divide,
                '(' => TokenKind.LeftParen,
                ')' => TokenKind.RightParen,
                _ => throw new ParserException($"Unexpected character '{c}'", i),
            };

            tokens.Add(new Token(kind, i));
        }

        // A number at the very end has no character after it to flush it.
        FlushNumber(tokens, number, expression.Length - number.Length);

        tokens.Add(new Token(TokenKind.End, expression.Length));
        return tokens;
    }

    /// <summary>
    /// Adds the collected <paramref name="number"/> as a number token, if there is one, and
    /// clears it. <paramref name="start"/> is the index of the number's first character.
    /// </summary>
    private static void FlushNumber(List<Token> tokens, StringBuilder number, int start)
    {
        if (number.Length == 0)
            return;

        var text = number.ToString();
        number.Clear();

        try
        {
            // Invariant culture: the decimal point is always '.', whatever the system language.
            // Rejects "1.2.3", "1..2" and a lone "."; accepts "5." and ".5".
            var value = decimal.Parse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
            tokens.Add(new Token(TokenKind.Number, start, value));
        }
        catch (FormatException ex)
        {
            throw new ParserException($"Invalid number '{text}'", start, ex);
        }
        catch (OverflowException ex)
        {
            throw new ParserException("The number is too large", start, ex);
        }
    }
}
