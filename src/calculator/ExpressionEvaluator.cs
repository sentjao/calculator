using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;

namespace Calculator.Core;

/// <summary>
/// Evaluates arithmetic expressions such as <c>+9-2*(3-.5)</c> with a recursive-descent
/// parser that computes the value while it parses:
/// <code>
/// expression = term { ("+" | "-") term }
/// term       = unary { ("*" | "/") unary }
/// unary      = ("+" | "-") unary | primary
/// primary    = number | "(" expression ")"
/// </code>
/// </summary>
/// <remarks>
/// One instance evaluates one expression: <c>new ExpressionEvaluator(expression, logger).Evaluate()</c>.
/// The result is computed on the first call to <see cref="Evaluate"/> and cached; later calls
/// return the same value, or throw the same <see cref="ClientException"/>, without parsing
/// or logging again. The class is thread-safe: only one thread ever runs the parser.
/// </remarks>
public sealed class ExpressionEvaluator
{
    /// <summary>
    /// Limit on nested parentheses and repeated signs. Deep recursion would otherwise end in a
    /// stack overflow, which crashes the process and can't be caught. Measured: about 157
    /// levels fit on a 256 KB thread stack (Debug), about 690 on a default 1 MB thread.
    /// <see cref="NestingScope"/> also checks the free stack, for threads with even smaller
    /// stacks.
    /// </summary>
    internal const int MaxNesting = 100;

    private readonly string _expression;
    private readonly ILogger<ExpressionEvaluator> _logger;
    private readonly Lazy<decimal> _result;

    // State of the parse; used only inside Compute, which runs once.
    private List<Token> _tokens = [];
    private int _index;
    private int _nestingDepth;

    // A regular constructor, not a primary one: it binds the Lazy to the instance method
    // Compute, which a field initializer can't do.
    /// <param name="expression">The expression to evaluate. Checked by <see cref="Evaluate"/>, not here.</param>
    /// <param name="logger">Receives the original exception when an evaluation fails.</param>
    /// <exception cref="ArgumentNullException"><paramref name="logger"/> is null.</exception>
    public ExpressionEvaluator(string expression, ILogger<ExpressionEvaluator> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _expression = expression;
        _logger = logger;

        // Default mode (ExecutionAndPublication): Compute runs once, on one thread, and its
        // result or its exception is cached for every later call.
        _result = new Lazy<decimal>(Compute);
    }

    /// <summary>
    /// Evaluates the expression with the usual precedence: parentheses first,
    /// then <c>*</c> and <c>/</c>, then <c>+</c> and <c>-</c>, left to right.
    /// </summary>
    /// <returns>
    /// The unrounded <see cref="decimal"/> result (28-29 significant digits). Use
    /// <see cref="ResultFormatter"/> to display it.
    /// </returns>
    /// <exception cref="ClientException">
    /// The expression is invalid, divides by zero, or has a number or result too large for
    /// <see cref="decimal"/>; or an unexpected error occurred (also for a null expression).
    /// The original error is logged; the exception holds only the text for the user.
    /// </exception>
    public decimal Evaluate() => _result.Value;

    private decimal Compute()
    {
        try
        {
            ArgumentNullException.ThrowIfNull(_expression);

            if (_expression.Length == 0)
            {
                throw new ParserException("The expression is empty", 0);
            }

            _tokens = Tokenizer.Tokenize(_expression);
            var value = ParseExpression();

            // Everything must be used up; otherwise "2)" would quietly return 2.
            if (Current.Kind != TokenKind.End)
            {
                throw new ParserException($"Unexpected {Describe(Current.Kind)}", Current.Position);
            }

            return value;
        }
        catch (ParserException ex)
        {
            Log(LogLevel.Information, ex, "The expression '{Expression}' could not be evaluated.");
            throw new ClientException(ClientMessage(ex, _expression.Length), ex.Position);
        }
        catch (Exception ex)
        {
            Log(LogLevel.Error, ex, "Unexpected error while evaluating the expression '{Expression}'.");
            throw new ClientException("An unexpected error occurred.");
        }
    }

    /// <summary>
    /// Logs the original exception with the expression. A failing logger (a locked or full log
    /// file) must not replace the <see cref="ClientException"/>, so its exceptions are ignored.
    /// </summary>
    private void Log(LogLevel level, Exception exception, string message)
    {
        try
        {
#pragma warning disable CA2254 // The template is one of the two constant strings above.
            _logger.Log(level, exception, message, _expression);
#pragma warning restore CA2254
        }
        catch (Exception)
        {
            // Nowhere left to report it; the client still gets its ClientException.
        }
    }

    private Token Current => _tokens[_index];

    private Token Consume() => _tokens[_index++];

    // expression = term { ("+" | "-") term }
    private decimal ParseExpression()
    {
        var left = ParseTerm();
        while (Current.Kind is TokenKind.Plus or TokenKind.Minus)
        {
            var op = Consume();
            var right = ParseTerm();
            left = Apply(op, left, right);
        }
        return left;
    }

    // term = unary { ("*" | "/") unary }
    private decimal ParseTerm()
    {
        var left = ParseUnary();
        while (Current.Kind is TokenKind.Multiply or TokenKind.Divide)
        {
            var op = Consume();
            var right = ParseUnary();
            if (op.Kind == TokenKind.Divide && right == 0m)
            {
                throw new ParserException("Division by zero", op.Position);
            }
            left = Apply(op, left, right);
        }
        return left;
    }

    // unary = ("+" | "-") unary | primary
    private decimal ParseUnary()
    {
        if (Current.Kind is TokenKind.Plus or TokenKind.Minus)
        {
            var sign = Consume();
            using (new NestingScope(this, sign))
            {
                var value = ParseUnary();
                return sign.Kind == TokenKind.Minus ? -value : value;
            }
        }
        return ParsePrimary();
    }

    // primary = number | "(" expression ")"
    private decimal ParsePrimary()
    {
        var token = Current;

        if (token.Kind == TokenKind.Number)
        {
            Consume();
            return token.Value;
        }

        if (token.Kind == TokenKind.LeftParen)
        {
            Consume();
            using (new NestingScope(this, token))
            {
                var value = ParseExpression();
                if (Current.Kind != TokenKind.RightParen)
                {
                    throw new ParserException("Expected ')'", Current.Position);
                }
                Consume();
                return value;
            }
        }

        throw new ParserException("Expected a number or '('", token.Position);
    }

    private static decimal Apply(Token op, decimal left, decimal right)
    {
        try
        {
            return op.Kind switch
            {
                TokenKind.Plus => left + right,
                TokenKind.Minus => left - right,
                TokenKind.Multiply => left * right,
                TokenKind.Divide => left / right,
                _ => throw new InvalidOperationException($"{op.Kind} is not a binary operator."),
            };
        }
        catch (OverflowException ex)
        {
            throw new ParserException("The result is too large", op.Position, ex);
        }
    }

    /// <summary>The text the user sees: the reason and where the problem is.</summary>
    private static string ClientMessage(ParserException ex, int expressionLength)
    {
        if (expressionLength == 0)
            return $"{ex.Reason}.";

        if (ex.Position >= expressionLength)
            return $"{ex.Reason} at the end of the expression.";

        return $"{ex.Reason} at position {ex.Position + 1}.";
    }

    // Only called after a complete expression, when the next token isn't the end. Operators
    // can't be next there: the loops in ParseExpression and ParseTerm would have taken them.
    private static string Describe(TokenKind kind) => kind switch
    {
        TokenKind.Number => "number",
        TokenKind.LeftParen => "'('",
        TokenKind.RightParen => "')'",
        _ => throw new InvalidOperationException($"{kind} can't follow a complete expression."),
    };

    /// <summary>
    /// One level of nesting (a parenthesis or a sign), used in a <c>using</c> block: entering
    /// checks the limits and then increases the depth, leaving decreases it. The checks come
    /// first, so a scope that fails to open leaves the depth unchanged.
    /// </summary>
    private sealed class NestingScope : IDisposable
    {
        private readonly ExpressionEvaluator _evaluator;

        public NestingScope(ExpressionEvaluator evaluator, Token token)
        {
            if (evaluator._nestingDepth >= MaxNesting)
            {
                throw new ParserException($"Too many nested parentheses or signs (more than {MaxNesting})", token.Position);
            }

            // A guard for threads with a very small stack, where even MaxNesting levels don't fit.
            if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            {
                throw new ParserException("The expression is nested too deeply", token.Position);
            }

            _evaluator = evaluator;
            _evaluator._nestingDepth++;
        }

        public void Dispose() => _evaluator._nestingDepth--;
    }
}
