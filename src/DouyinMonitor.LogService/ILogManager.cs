using Serilog.Events;

namespace DouyinMonitor.LogService;

/// <summary>
/// Interface for structured logging with TraceId support.
/// </summary>
public interface ILogManager
{
    /// <summary>Write a log message at the specified level.</summary>
    void Write(LogEventLevel level, string module, string message, string? errorCode = null,
             string? traceId = null, Exception? exception = null, object? context = null);

    /// <summary>Log at Information level.</summary>
    void Info(string module, string message, string? traceId = null, object? context = null);

    /// <summary>Log at Warning level.</summary>
    void Warn(string module, string message, string? errorCode = null, string? traceId = null, object? context = null);

    /// <summary>Log at Error level.</summary>
    void Error(string module, string message, string? errorCode = null, string? traceId = null,
               Exception? exception = null, object? context = null);

    /// <summary>Log at Fatal level.</summary>
    void Fatal(string module, string message, string? errorCode = null, string? traceId = null,
               Exception? exception = null, object? context = null);

    /// <summary>Initialize the database for structured log storage.</summary>
    Task InitializeDatabaseAsync();

    /// <summary>Close and flush all sinks.</summary>
    void Close();
}
