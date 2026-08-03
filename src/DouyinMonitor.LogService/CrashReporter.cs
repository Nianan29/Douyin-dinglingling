using System.Diagnostics;

namespace DouyinMonitor.LogService;

/// <summary>
/// Handles unhandled exceptions, generates crash dumps, and logs fatal errors.
/// </summary>
public static class CrashReporter
{
    private static ILogManager? _logManager;
    private static string _dumpDirectory = "dumps";

    public static void Initialize(ILogManager logManager, string dumpDirectory = "dumps")
    {
        _logManager = logManager;
        _dumpDirectory = dumpDirectory;

        Directory.CreateDirectory(dumpDirectory);

        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        var exception = e.ExceptionObject as Exception ?? new Exception("Unknown fatal error");
        var isTerminating = e.IsTerminating;

        _logManager?.Fatal("System", "Unhandled exception",
            errorCode: "E_SYS_001",
            exception: exception,
            context: new { IsTerminating = isTerminating });

        WriteCrashDump(exception);
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        _logManager?.Error("System", "Unobserved task exception",
            errorCode: "E_SYS_001",
            exception: e.Exception);
        e.SetObserved();
    }

    private static void WriteCrashDump(Exception exception)
    {
        try
        {
            var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            var dumpPath = Path.Combine(_dumpDirectory, $"crash-{timestamp}.log");

            var content = $"""
                Crash Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}
                Exception: {exception.GetType().FullName}
                Message: {exception.Message}
                Stack Trace:
                {exception.StackTrace}

                Inner Exception: {exception.InnerException?.Message}

                Process Info:
                  PID: {Environment.ProcessId}
                  OS: {Environment.OSVersion}
                  64-bit: {Environment.Is64BitProcess}
                  CLR: {Environment.Version}
                  Working Set: {Environment.WorkingSet / 1024 / 1024} MB
                """;

            File.WriteAllText(dumpPath, content);
        }
        catch
        {
            // Last-resort: can't do much if crash dump writing itself fails
        }
    }
}
