using System.Globalization;
using Calculator.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Calculator.Gui;

/// <summary>
/// The calculator's state and logic, with no WPF types, so it can be tested without a window.
/// </summary>
/// <remarks>
/// <para>
/// The window shows two lines: a small one (<see cref="History"/>: the evaluated expression,
/// or the error message) and a large one (<see cref="Expression"/>: what is being typed, or
/// the result).
/// </para>
/// <para>
/// CommunityToolkit.Mvvm generates the code behind the attributes: each
/// <c>[ObservableProperty]</c> gets a body that raises <c>PropertyChanged</c>, and each
/// <c>[RelayCommand]</c> method becomes a command named after it, for example
/// <see cref="Input"/> becomes <c>InputCommand</c>.
/// </para>
/// </remarks>
public sealed partial class CalculatorViewModel : ObservableObject
{
    private const string Zero = "0";
    private const string Operators = "+-*/";

    /// <summary>Shown after the problem character when the problem is at the end.</summary>
    internal const string EndOfExpressionMarker = "_";

    /// <summary>The exact value of the last result, kept to reformat it when the precision changes.</summary>
    private decimal _result;

    public CalculatorViewModel()
    {
        Expression = Zero;
        History = string.Empty;
        DecimalPlaces = ResultFormatter.DefaultDecimalPlaces;
    }

    /// <summary>What is being typed, or the result after <c>=</c> (the current value).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ExpressionBeforeError), nameof(ErrorText), nameof(ExpressionAfterError))]
    [NotifyCanExecuteChangedFor(nameof(InputCommand))]
    public partial string Expression { get; private set; }

    /// <summary>The expression that produced the result, as "2+3 =", or empty.</summary>
    [ObservableProperty]
    public partial string History { get; private set; }

    /// <summary>The message of the last error, or null when there is none.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? ErrorMessage { get; private set; }

    /// <summary>Where the error is in <see cref="Expression"/>; null when there's no place to show.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ExpressionBeforeError), nameof(ErrorText), nameof(ExpressionAfterError))]
    public partial int? ErrorPosition { get; private set; }

    /// <summary>True right after a successful <c>=</c>, while <see cref="Expression"/> holds the result.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InputCommand))]
    public partial bool ShowsResult { get; private set; }

    /// <summary>The number of decimal places in the result, 0 to 20.</summary>
    [ObservableProperty]
    public partial int DecimalPlaces { get; set; }

    public bool HasError => ErrorMessage is not null;

    public IReadOnlyList<int> DecimalPlacesOptions { get; } =
        Enumerable.Range(ResultFormatter.MinDecimalPlaces, ResultFormatter.MaxDecimalPlaces - ResultFormatter.MinDecimalPlaces + 1).ToList();

    // The expression in three parts, so the view can show the problem character in red.
    public string ExpressionBeforeError => ErrorPosition is { } position ? Expression[..position] : Expression;

    public string ErrorText => ErrorPosition switch
    {
        null => string.Empty,
        var position when position >= Expression.Length => EndOfExpressionMarker,
        var position => Expression[position.Value].ToString(),
    };

    public string ExpressionAfterError =>
        ErrorPosition is { } position &&
        position < Expression.Length
            ? Expression[(position + 1)..]
            : string.Empty;

    /// <summary>Appends a digit, '.', an operator or a parenthesis.</summary>
    [RelayCommand(CanExecute = nameof(CanInput))]
    private void Input(string? key)
    {
        // A command's Execute doesn't check CanExecute by itself.
        if (!CanInput(key))
            return;

        var c = key![0];
        ClearError();

        if (ShowsResult)
        {
            ShowsResult = false;
            History = string.Empty;

            // An operator goes on from the result; anything else starts a new calculation.
            Expression = Operators.Contains(c) ? Expression + c : Start(c);
            return;
        }

        Expression = Expression == Zero ? Start(c) : Expression + c;
    }

    /// <summary>
    /// The two checks done while typing; every other error is left to the evaluator.
    /// A second '.' in the same number and a ')' with no '(' open can never become valid.
    /// </summary>
    private bool CanInput(string? key)
    {
        if (key is not { Length: 1 } ||
            !IsInputCharacter(key[0]))
            return false;

        // After a result, anything but an operator starts a new calculation, so the checks
        // look at an empty expression: '.' is allowed, ')' is not.
        var expression =
            ShowsResult &&
            !Operators.Contains(key[0])
                ? string.Empty
                : Expression;

        return key[0] switch
        {
            '.' => !TrailingNumber(expression).Contains('.'),
            ')' => expression.Count(ch => ch == '(') > expression.Count(ch => ch == ')'),
            _ => true,
        };
    }

    /// <summary>Evaluates the expression and shows the result, or the error.</summary>
    [RelayCommand]
    private void Evaluate()
    {
        if (ShowsResult)
            return;

        try
        {
            _result = new ExpressionEvaluator(Expression).Evaluate();
            History = Expression + " =";
            ShowsResult = true;
            Expression = ResultFormatter.Format(_result, DecimalPlaces);
        }
        catch (ClientException ex)
        {
            ErrorMessage = ex.Message;
            ErrorPosition = ex.Position;
        }
    }

    /// <summary>Resets to 0.</summary>
    [RelayCommand]
    private void Clear()
    {
        ClearError();
        ShowsResult = false;
        History = string.Empty;
        Expression = Zero;
    }

    /// <summary>Removes the last character; the result, too, can be edited this way.</summary>
    [RelayCommand]
    private void Backspace()
    {
        ClearError();
        ShowsResult = false;
        History = string.Empty;
        Expression = Expression.Length > 1 ? Expression[..^1] : Zero;
    }

    // The dropdown offers only valid values; anything else is a programming error.
    partial void OnDecimalPlacesChanging(int value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, ResultFormatter.MinDecimalPlaces);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, ResultFormatter.MaxDecimalPlaces);
    }

    // Reformats the result shown, from its exact value, when the precision changes.
    partial void OnDecimalPlacesChanged(int value)
    {
        if (ShowsResult)
        {
            Expression = ResultFormatter.Format(_result, value);
        }
    }

    private void ClearError()
    {
        ErrorMessage = null;
        ErrorPosition = null;
    }

    // The first character of a new calculation: '.' becomes "0.", an operator goes on from 0.
    private static string Start(char c) => c switch
    {
        '.' => Zero + ".",
        _ when Operators.Contains(c) => Zero + c,
        _ => c.ToString(CultureInfo.InvariantCulture),
    };

    // The digits and '.' at the end of the expression: the number being typed.
    private static string TrailingNumber(string expression)
    {
        var start = expression.Length;
        while (start > 0 &&
               IsNumberCharacter(expression[start - 1]))
        {
            start--;
        }
        return expression[start..];
    }

    private static bool IsNumberCharacter(char c) =>
        char.IsAsciiDigit(c) ||
        c == '.';

    private static bool IsInputCharacter(char c) =>
        IsNumberCharacter(c) ||
        c == '(' ||
        c == ')' ||
        Operators.Contains(c);
}
