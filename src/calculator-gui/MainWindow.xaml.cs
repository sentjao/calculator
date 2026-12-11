using System.Windows;
using System.Windows.Input;

namespace Calculator.Gui;

/// <summary>The calculator window. All logic is in <see cref="CalculatorViewModel"/>.</summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private CalculatorViewModel ViewModel => (CalculatorViewModel)DataContext;

    // Typed characters go to the same commands as the buttons. TextInput gives the character
    // itself, so '(' and '*' work whatever the keyboard layout. Enter, Backspace and Esc are
    // key bindings in the XAML. The window has no text box, so every typed character is
    // handled here; otherwise the precision dropdown, when it has the focus, would take digits.
    private void OnPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = true;

        if (e.Text == "=")
        {
            ViewModel.EvaluateCommand.Execute(null);
        }
        else if (ViewModel.InputCommand.CanExecute(e.Text))
        {
            ViewModel.InputCommand.Execute(e.Text);
        }
    }
}
