using System.Diagnostics;
using System.IO;
using System.Windows;

namespace UsageMonitor;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        var exeDir = Path.GetDirectoryName(Process.GetCurrentProcess().MainModule?.FileName)
                     ?? AppContext.BaseDirectory;
        var crashLog = Path.Combine(exeDir, "usagemonitor.log");

        try
        {
            File.AppendAllText(crashLog,
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}  [PROGRAM.MAIN] Process started, exeDir={exeDir}{Environment.NewLine}");

            var app = new App();
            app.InitializeComponent();
            app.Run();
        }
        catch (Exception ex)
        {
            var msg = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}  [CRASH] {ex.GetType().Name}: {ex.Message}{Environment.NewLine}{ex.StackTrace}{Environment.NewLine}";
            File.AppendAllText(crashLog, msg);

            MessageBox.Show(
                $"Usage Monitor failed to start.\n\n{ex.GetType().Name}: {ex.Message}\n\nFull details in:\n{crashLog}",
                "Usage Monitor — Startup Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }
}
