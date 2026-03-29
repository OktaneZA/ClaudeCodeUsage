using System.IO;

namespace UsageMonitor;

/// <summary>
/// Simple append-only file logger. Writes to usagemonitor.log next to the exe.
/// Thread-safe via lock.
/// </summary>
public static class Logger
{
    private static readonly string LogPath =
        Path.Combine(
            Path.GetDirectoryName(System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName)
            ?? AppContext.BaseDirectory,
            "usagemonitor.log");

    private static readonly object _lock = new();

    public static void Log(string message)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}  {message}";
        try
        {
            lock (_lock)
            {
                File.AppendAllText(LogPath, line + Environment.NewLine);
            }
        }
        catch { /* never crash because of logging */ }

        System.Diagnostics.Debug.WriteLine(line);
    }

    public static void Log(string message, Exception ex) =>
        Log($"{message} | {ex.GetType().Name}: {ex.Message}{Environment.NewLine}  StackTrace: {ex.StackTrace}");
}
