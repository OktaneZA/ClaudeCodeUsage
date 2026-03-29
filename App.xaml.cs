using System.Windows;
using System.Windows.Threading;

namespace UsageMonitor;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        Logger.Log("=== UsageMonitor starting ===");
        Logger.Log($"BaseDirectory: {AppContext.BaseDirectory}");
        Logger.Log($"OS: {Environment.OSVersion}");
        Logger.Log($"Runtime: {Environment.Version}");

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Logger.Log($"=== UsageMonitor exiting (code {e.ApplicationExitCode}) ===");
        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Logger.Log("UNHANDLED UI EXCEPTION", e.Exception);
        MessageBox.Show(
            $"An unexpected error occurred:\n\n{e.Exception.Message}\n\nSee usagemonitor.log for details.",
            "Usage Monitor — Error",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }

    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
            Logger.Log("UNHANDLED BACKGROUND EXCEPTION", ex);
        else
            Logger.Log($"UNHANDLED BACKGROUND EXCEPTION (non-Exception): {e.ExceptionObject}");
    }
}
