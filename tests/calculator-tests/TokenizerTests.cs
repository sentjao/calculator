using Calculator.Core;

namespace Calculator.Tests;

public class TokenizerTests
{
    [Fact]
    public void Every_kind_of_token_is_recognized_with_its_position()
    {
        var tokens = Tokenizer.Tokenize("(1.5+2)*-3/4");

        Assert.Equal(
            [
                new Token(TokenKind.LeftParen, 0),
                new Token(TokenKind.Number, 1, 1.5m),
                new Token(TokenKind.Plus, 4),
                new Token(TokenKind.Number, 5, 2m),
                new Token(TokenKind.RightParen, 6),
                new Token(TokenKind.Multiply, 7),
                new Token(TokenKind.Minus, 8),
                new Token(TokenKind.Number, 9, 3m),
                new Token(TokenKind.Divide, 10),
                new Token(TokenKind.Number, 11, 4m),
                new Token(TokenKind.End, 12),
            ],
            tokens);
    }

    [Fact]
    public void The_example_4_plus_point_2_gives_three_tokens_and_end()
    {
        Assert.Equal(
            [
                new Token(TokenKind.Number, 0, 4m),
                new Token(TokenKind.Plus, 1),
                new Token(TokenKind.Number, 2, 0.2m),
                new Token(TokenKind.End, 4),
            ],
            Tokenizer.Tokenize("4+.2"));
    }

    [Fact]
    public void An_empty_string_gives_only_the_end_token()
    {
        Assert.Equal([new Token(TokenKind.End, 0)], Tokenizer.Tokenize(string.Empty));
    }

    [Fact]
    public void Adjacent_digits_form_one_number()
    {
        var tokens = Tokenizer.Tokenize("12345");
        Assert.Equal(2, tokens.Count);
        Assert.Equal(12345m, tokens[0].Value);
    }

    [Fact]
    public void A_number_at_the_end_is_flushed()
    {
        Assert.Equal(
            [
                new Token(TokenKind.Number, 0, 1m),
                new Token(TokenKind.Plus, 1),
                new Token(TokenKind.Number, 2, 23.5m),
                new Token(TokenKind.End, 6),
            ],
            Tokenizer.Tokenize("1+23.5"));
    }

    [Fact]
    public void A_malformed_number_is_reported_at_its_start_with_the_original_exception()
    {
        var ex = Assert.Throws<ParserException>(() => Tokenizer.Tokenize("2+3.4.5"));
        Assert.Equal(2, ex.Position);
        Assert.IsType<FormatException>(ex.InnerException);
    }

    [Fact]
    public void An_unknown_character_is_reported_at_its_position()
    {
        var ex = Assert.Throws<ParserException>(() => Tokenizer.Tokenize("12x"));
        Assert.Equal(2, ex.Position);
        Assert.Equal("Unexpected character 'x' at position 3.", ex.Message);
    }
}
