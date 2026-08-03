using Serilog;
using Serilog.Events;

namespace DouyinMonitor.LogService;

/// <summary>
/// Centralized logging service using Serilog with file sink.
/// </summary>
public class LogManager : ILogManager, IDisposable
{
    private readonly ILogger _logger;
    private readonly DatabaseManager _db;
    private bool _disposed;

    public LogManager(string logDirectory = "logs", LogEventLevel minimumLevel = LogEventLevel.Information)
    {
        Directory.CreateDirectory(logDirectory);

        _logger = new LoggerConfiguration()
            .MinimumLevel.Is(minimumLevel)
            .Enrich.WithProperty("App", "DouyinMonitor")
            .Enrich.With(new ThreadIdEnricher())
            .Enrich.FromLogContext()
            .WriteTo.File(
                Path.Combine(logDirectory, "log-.txt"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 7,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] [{Module}] [{ThreadId}] [{TraceId}] [{ErrorCode}] {Message:lj}{NewLine}{Exception}")
            .CreateLogger();

        _db = new DatabaseManager(Path.Combine(logDirectory, "monitor.db"));
    }

    public async Task InitializeDatabaseAsync()
    {
        await _db.InitializeAsync();
    }

    public void Write(LogEventLevel level, string module, string message, string? errorCode = null,
                    string? traceId = null, Exception? exception = null, object? context = null)
    {
        var enriched = _logger
            .ForContext("Module", module)
            .ForContext("TraceId", traceId ?? string.Empty)
            .ForContext("ErrorCode", errorCode ?? string.Empty);

        if (context != null)
            enriched = enriched.ForContext("Context", context, destructureObjects: true);

        enriched.Write(level, exception, message);
    }

    public void Info(string module, string message, string? traceId = null, object? context = null)
        => Write(LogEventLevel.Information, module, message, traceId: traceId, context: context);

    public void Warn(string module, string message, string? errorCode = null, string? traceId = null, object? context = null)
        => Write(LogEventLevel.Warning, module, message, errorCode, traceId, context: context);

    public void Error(string module, string message, string? errorCode = null, string? traceId = null,
                      Exception? exception = null, object? context = null)
        => Write(LogEventLevel.Error, module, message, errorCode, traceId, exception, context);

    public void Fatal(string module, string message, string? errorCode = null, string? traceId = null,
                      Exception? exception = null, object? context = null)
        => Write(LogEventLevel.Fatal, module, message, errorCode, traceId, exception, context);

    public void Close()
    {
        Serilog.Log.CloseAndFlush();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Close();
    }
}

/// <summary>
/// Custom enricher that adds the managed thread ID to log events.
/// </summary>
internal class ThreadIdEnricher : Serilog.Core.ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, Serilog.Core.ILogEventPropertyFactory propertyFactory)
    {
        logEvent.AddPropertyIfAbsent(propertyFactory.CreateProperty(
            "ThreadId", Environment.CurrentManagedThreadId));
    }
}
