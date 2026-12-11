using System.IO;
using System.Windows;
using System.Windows.Threading;
using Calculator.Core;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Extensions.Logging;

namespace Calculator.Gui;

/// <summary>
/// Starts the app: sets up logging, catches what nobody else caught, and opens the window.
/// The only class that knows the log goes to Serilog; everything else uses
/// <see cref="CalculatorLogging"/>.
/// </summary>
public partial class App : Application
{
    private const string UnexpectedErrorMessage = "An unexpected error occurred.";

    // Fetched when used, not stored: see CalculatorLogging.
    private static Microsoft.Extensions.Logging.ILogger Logger => CalculatorLogging.LoggerFactory.CreateLogger<App>();

    /// <summary>The log file next to the exe; Serilog adds the date: calculator-gui-20261211.log.</summary>
    private static string LogFilePath => Path.Combine(AppContext.BaseDirectory, "logs", "calculator-gui-.log");

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // First, so that everything after this is logged.
        var serilog = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                LogFilePath,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 7,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] [{SourceContext}] {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
        CalculatorLogging.LoggerFactory = new SerilogLoggerFactory(serilog, dispose: true);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

        Logger.LogInformation("The calculator started.");
        new MainWindow { DataContext = new CalculatorViewModel() }.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Logger.LogInformation("The calculator closed.");

        // Writes out whatever is still buffered and closes the file.
        CalculatorLogging.LoggerFactory.Dispose();
        base.OnExit(e);
    }

    // An exception on the UI thread that nothing caught: log it, tell the user, keep running.
    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Logger.LogError(e.Exception, "Unhandled exception on the UI thread.");
        MessageBox.Show(UnexpectedErrorMessage, "Calculator", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }

    // An exception on another thread: the process ends anyway, so at least log it.
    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        Logger.LogCritical(e.ExceptionObject as Exception, "Unhandled exception; the calculator is closing.");
        CalculatorLogging.LoggerFactory.Dispose();
    }
}
