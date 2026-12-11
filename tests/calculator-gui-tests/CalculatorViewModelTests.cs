using System.ComponentModel;

namespace Calculator.Gui.Tests;

/// <summary>The calculator's behavior, driven through the same commands the buttons use.</summary>
public class CalculatorViewModelTests
{
    private readonly CalculatorViewModel _vm = new();

    /// <summary>Presses each key in turn: '=' evaluates, 'C' clears, '<' is backspace, anything else is input.</summary>
    private CalculatorViewModel Press(string keys)
    {
        foreach (var key in keys)
        {
            switch (key)
            {
                case '=':
                    _vm.EvaluateCommand.Execute(null);
                    break;
                case 'C':
                    _vm.ClearCommand.Execute(null);
                    break;
                case '<':
                    _vm.BackspaceCommand.Execute(null);
                    break;
                default:
                    _vm.InputCommand.Execute(key.ToString());
                    break;
            }
        }
        return _vm;
    }

    private bool CanInput(string key) => _vm.InputCommand.CanExecute(key);

    // Starting state and typing over 0

    [Fact]
    public void Starts_at_zero_with_no_history_and_no_error()
    {
        Assert.Equal("0", _vm.Expression);
        Assert.Equal(string.Empty, _vm.History);
        Assert.False(_vm.HasError);
        Assert.False(_vm.ShowsResult);
        Assert.Equal(10, _vm.DecimalPlaces);
    }

    [Theory]
    [InlineData("7", "7")]
    [InlineData("(", "(")]
    [InlineData(".", "0.")]
    [InlineData("+", "0+")]
    [InlineData("-", "0-")]
    [InlineData("*", "0*")]
    [InlineData("/", "0/")]
    public void The_first_key_replaces_or_continues_the_zero(string key, string expected)
    {
        Assert.Equal(expected, Press(key).Expression);
    }

    [Fact]
    public void Keys_are_appended()
    {
        Assert.Equal("12.5*(3-4)/2", Press("12.5*(3-4)/2").Expression);
    }

    [Fact]
    public void A_zero_inside_an_expression_is_kept()
    {
        Assert.Equal("10+0", Press("10+0").Expression);
    }

    // Evaluating

    [Fact]
    public void Equals_shows_the_result_and_the_expression_above_it()
    {
        Press("2+3*4=");

        Assert.Equal("14", _vm.Expression);
        Assert.Equal("2+3*4 =", _vm.History);
        Assert.True(_vm.ShowsResult);
        Assert.False(_vm.HasError);
    }

    [Fact]
    public void Equals_on_the_starting_zero_gives_zero()
    {
        Assert.Equal("0", Press("=").Expression);
    }

    [Fact]
    public void Equals_again_changes_nothing()
    {
        Press("2+3==");

        Assert.Equal("5", _vm.Expression);
        Assert.Equal("2+3 =", _vm.History);
    }

    [Fact]
    public void An_operator_after_a_result_continues_from_it()
    {
        Press("2+3=*");

        Assert.Equal("5*", _vm.Expression);
        Assert.Equal(string.Empty, _vm.History);
        Assert.False(_vm.ShowsResult);
    }

    [Fact]
    public void A_negative_result_continues_with_its_sign()
    {
        Assert.Equal("-6", Press("2-5=*2=").Expression);
    }

    [Theory]
    [InlineData("7", "7")]
    [InlineData(".", "0.")]
    [InlineData("(", "(")]
    public void A_digit_point_or_parenthesis_after_a_result_starts_a_new_calculation(string key, string expected)
    {
        Press("2+3=");
        Press(key);

        Assert.Equal(expected, _vm.Expression);
        Assert.Equal(string.Empty, _vm.History);
    }

    [Fact]
    public void The_displayed_result_is_what_continues()
    {
        // 1/3 is shown as 0.3333333333 at 10 places, and that is what is multiplied.
        Assert.Equal("0.9999999999", Press("1/3=*3=").Expression);
    }

    // Clear and backspace

    [Fact]
    public void Clear_resets_to_zero()
    {
        Press("2+3=");
        Press("C");

        Assert.Equal("0", _vm.Expression);
        Assert.Equal(string.Empty, _vm.History);
        Assert.False(_vm.ShowsResult);
    }

    [Fact]
    public void Backspace_removes_the_last_character()
    {
        Assert.Equal("12+", Press("12+3<").Expression);
    }

    [Fact]
    public void Backspace_on_the_last_character_leaves_zero()
    {
        Assert.Equal("0", Press("7<").Expression);
        Assert.Equal("0", Press("<").Expression);
    }

    [Fact]
    public void Backspace_after_a_result_edits_the_result()
    {
        Press("1+0.5=<");

        Assert.Equal("1.", _vm.Expression);
        Assert.Equal(string.Empty, _vm.History);
        Assert.False(_vm.ShowsResult);
    }

    // Errors

    [Fact]
    public void An_error_shows_the_message_and_keeps_the_expression()
    {
        Press("2+*3=");

        Assert.True(_vm.HasError);
        Assert.Equal("Expected a number or '(' at position 3.", _vm.ErrorMessage);
        Assert.Equal("2+*3", _vm.Expression);
        Assert.False(_vm.ShowsResult);
    }

    [Fact]
    public void The_problem_character_is_split_out_for_highlighting()
    {
        Press("2+*3=");

        Assert.Equal(2, _vm.ErrorPosition);
        Assert.Equal("2+", _vm.ExpressionBeforeError);
        Assert.Equal("*", _vm.ErrorText);
        Assert.Equal("3", _vm.ExpressionAfterError);
    }

    [Fact]
    public void A_problem_at_the_end_is_marked_after_the_expression()
    {
        Press("2+=");

        Assert.Equal("Expected a number or '(' at the end of the expression.", _vm.ErrorMessage);
        Assert.Equal("2+", _vm.ExpressionBeforeError);
        Assert.Equal(CalculatorViewModel.EndOfExpressionMarker, _vm.ErrorText);
        Assert.Equal(string.Empty, _vm.ExpressionAfterError);
    }

    [Fact]
    public void Without_an_error_the_whole_expression_is_before_the_error()
    {
        Press("2+3");

        Assert.Equal("2+3", _vm.ExpressionBeforeError);
        Assert.Equal(string.Empty, _vm.ErrorText);
        Assert.Equal(string.Empty, _vm.ExpressionAfterError);
    }

    [Fact]
    public void Division_by_zero_is_shown_as_an_error()
    {
        Press("5/(2-2)=");

        Assert.Equal("Division by zero at position 2.", _vm.ErrorMessage);
        Assert.Equal("/", _vm.ErrorText);
    }

    [Fact]
    public void Backspace_after_an_error_clears_it_and_edits_the_expression()
    {
        Press("2+*3=<<");

        Assert.False(_vm.HasError);
        Assert.Null(_vm.ErrorPosition);
        Assert.Equal("2+", _vm.Expression);
        Assert.Equal("5", Press("3=").Expression);
    }

    [Fact]
    public void A_key_after_an_error_clears_it_and_appends()
    {
        Press("2+=");
        Press("3");

        Assert.False(_vm.HasError);
        Assert.Equal("2+3", _vm.Expression);
    }

    [Fact]
    public void Clear_after_an_error_resets_to_zero()
    {
        Press("2+*3=C");

        Assert.False(_vm.HasError);
        Assert.Equal("0", _vm.Expression);
    }

    // Checks while typing

    [Theory]
    [InlineData("2.5")]
    [InlineData("2.")]
    [InlineData("(1+.")]
    [InlineData("0.")]
    public void A_second_point_in_a_number_is_refused(string keys)
    {
        Press(keys);
        Assert.False(CanInput("."));
    }

    [Theory]
    [InlineData("2")]
    [InlineData("2.5+")]
    [InlineData("2.5*(")]
    [InlineData("2.5+3")]
    public void A_point_in_a_new_number_is_allowed(string keys)
    {
        Press(keys);
        Assert.True(CanInput("."));
    }

    [Fact]
    public void Backspace_over_the_point_allows_it_again()
    {
        Press("2.");
        Assert.False(CanInput("."));

        Press("<");
        Assert.True(CanInput("."));
    }

    [Theory]
    [InlineData("2")]
    [InlineData("(2)")]
    [InlineData("((1)+(2))")]
    public void A_closing_parenthesis_without_an_open_one_is_refused(string keys)
    {
        Press(keys);
        Assert.False(CanInput(")"));
    }

    [Theory]
    [InlineData("(")]
    [InlineData("(2")]
    [InlineData("((1)+2")]
    public void A_closing_parenthesis_is_allowed_while_one_is_open(string keys)
    {
        Press(keys);
        Assert.True(CanInput(")"));
    }

    [Fact]
    public void After_a_result_a_point_is_allowed_and_a_closing_parenthesis_is_not()
    {
        Press("1.5*1=");

        Assert.Equal("1.5", _vm.Expression);
        Assert.True(CanInput("."));
        Assert.False(CanInput(")"));
    }

    [Theory]
    [InlineData("x")]
    [InlineData(" ")]
    [InlineData("=")]
    [InlineData("12")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("٣")]
    public void Anything_but_one_input_character_is_refused(string? key)
    {
        Assert.False(CanInput(key!));
    }

    [Fact]
    public void A_refused_key_is_ignored_even_if_executed()
    {
        // A command's Execute doesn't check CanExecute, so Input checks it itself.
        Press("2.5");
        _vm.InputCommand.Execute(".");
        _vm.InputCommand.Execute("x");
        _vm.InputCommand.Execute(")");

        Assert.Equal("2.5", _vm.Expression);
    }

    [Fact]
    public void The_input_command_tells_the_buttons_to_check_again_when_the_expression_changes()
    {
        var raised = 0;
        _vm.InputCommand.CanExecuteChanged += (_, _) => raised++;

        Press("2");

        Assert.True(raised > 0);
    }

    // Precision

    [Fact]
    public void Changing_the_precision_reformats_the_result_from_its_exact_value()
    {
        Press("1/3=");
        Assert.Equal("0.3333333333", _vm.Expression);

        _vm.DecimalPlaces = 2;
        Assert.Equal("0.33", _vm.Expression);

        _vm.DecimalPlaces = 4;
        Assert.Equal("0.3333", _vm.Expression);
    }

    [Fact]
    public void Changing_the_precision_while_typing_leaves_the_expression_alone()
    {
        Press("1/3");
        _vm.DecimalPlaces = 2;

        Assert.Equal("1/3", _vm.Expression);
        Assert.Equal("0.33", Press("=").Expression);
    }

    [Fact]
    public void At_zero_places_only_the_displayed_result_is_rounded()
    {
        _vm.DecimalPlaces = 0;

        Assert.Equal("2", Press("3/2=").Expression);
        Assert.Equal("3", Press("C3/2*2=").Expression);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(21)]
    public void A_precision_outside_0_to_20_is_rejected(int decimalPlaces)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _vm.DecimalPlaces = decimalPlaces);
        Assert.Equal(10, _vm.DecimalPlaces);
    }

    [Fact]
    public void The_precision_options_are_0_to_20()
    {
        Assert.Equal(Enumerable.Range(0, 21), _vm.DecimalPlacesOptions);
    }

    // Notifications for the view

    [Fact]
    public void The_display_parts_are_announced_when_the_expression_changes()
    {
        var changed = new List<string?>();
        ((INotifyPropertyChanged)_vm).PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        Press("2");

        Assert.Contains(nameof(CalculatorViewModel.Expression), changed);
        Assert.Contains(nameof(CalculatorViewModel.ExpressionBeforeError), changed);
        Assert.Contains(nameof(CalculatorViewModel.ErrorText), changed);
        Assert.Contains(nameof(CalculatorViewModel.ExpressionAfterError), changed);
    }

    [Fact]
    public void An_error_announces_the_message_and_the_highlight()
    {
        var changed = new List<string?>();
        Press("2+");
        ((INotifyPropertyChanged)_vm).PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        Press("=");

        Assert.Contains(nameof(CalculatorViewModel.ErrorMessage), changed);
        Assert.Contains(nameof(CalculatorViewModel.HasError), changed);
        Assert.Contains(nameof(CalculatorViewModel.ErrorText), changed);
    }
}
