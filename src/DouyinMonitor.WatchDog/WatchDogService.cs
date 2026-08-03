using DouyinMonitor.ConfigService;
using DouyinMonitor.LogService;
using DouyinMonitor.Shared.DTOs;

namespace DouyinMonitor.WatchDog;

/// <summary>
/// WatchDog service that monitors thread heartbeats and system resources.
/// Triggers circuit breaker and recovery actions when thresholds are exceeded.
/// </summary>
public class WatchDogService : IWatchDogService
{
    private readonly ILogManager _log;
    private readonly WatchDogConfig _config;
    private readonly HealthMonitor _healthMonitor;
    private readonly CircuitBreaker _circuitBreaker;
    private readonly Dictionary<string, DateTime> _heartbeats = new();
    private readonly object _lock = new();
    private CancellationTokenSource? _cts;
    private Task? _loopTask;

    public HealthReport LatestReport { get; private set; } = new();
    public event EventHandler<HealthReport>? HealthReportGenerated;
    public event EventHandler<string>? RecoveryActionTriggered;

    public WatchDogService(AppConfig config, ILogManager log)
    {
        _log = log;
        _config = config.WatchDog;
        _healthMonitor = new HealthMonitor();
        _circuitBreaker = new CircuitBreaker(
            _config.CpuWarningThreshold,
            _config.CpuCircuitBreakerDurationSeconds);

        _circuitBreaker.Tripped += OnCircuitBreakerTripped;
        _circuitBreaker.Reset += OnCircuitBreakerReset;

        _log.Info("WatchDog", "WatchDog service initialized");
    }

    public Task StartAsync(CancellationToken ct)
    {
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        // Fire-and-forget: the loop runs indefinitely on a background thread.
        // We must NOT return the loop Task — callers await StartAsync, and the
        // loop never completes by design (it only stops on cancellation).
        _loopTask = Task.Run(() => RunLoop(_cts.Token), _cts.Token);
        _log.Info("WatchDog", "WatchDog loop started");
        return Task.CompletedTask;
    }

    public void RegisterHeartbeat(string threadName)
    {
        lock (_lock)
        {
            _heartbeats[threadName] = DateTime.UtcNow;
        }
    }

    public void Stop()
    {
        _cts?.Cancel();
        // Clear all registered heartbeats when stopping
        lock (_lock)
        {
            _heartbeats.Clear();
        }
    }

    private async Task RunLoop(CancellationToken ct)
    {
        _log.Info("WatchDog", "WatchDog loop started");

        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(
                    TimeSpan.FromSeconds(_config.HealthCheckIntervalSeconds), ct);

                // Self heartbeat
                RegisterHeartbeat("WatchDog");

                var report = GenerateHealthReport();
                LatestReport = report;

                // Check for stale heartbeats
                CheckHeartbeats(report);

                // Update circuit breaker
                _circuitBreaker.Update(report.CpuUsagePercent);

                HealthReportGenerated?.Invoke(this, report);

                if (!report.IsHealthy)
                    _log.Warn("WatchDog", $"Unhealthy: {report.UnhealthyReason}");
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        _log.Info("WatchDog", "WatchDog loop stopped");
    }

    private HealthReport GenerateHealthReport()
    {
        var report = new HealthReport
        {
            CaptureThreadLastHeartbeat = GetHeartbeat("CaptureThread"),
            RecognitionThreadLastHeartbeat = GetHeartbeat("RecognitionThread"),
            PushWorkerLastHeartbeat = GetHeartbeat("PushWorker"),
            WatchDogLastHeartbeat = GetHeartbeat("WatchDog"),
            CpuUsagePercent = _healthMonitor.GetCpuUsagePercent(),
            MemoryUsageMB = _healthMonitor.GetMemoryUsageMB(),
            GdiObjectCount = _healthMonitor.GetGdiObjectCount(),
            ThreadCount = _healthMonitor.GetThreadCount(),
            IsCpuCircuitBreakerActive = _circuitBreaker.IsActive
        };

        // Health checks
        if (report.MemoryUsageMB > _config.MemoryWarningThresholdMB)
        {
            report.IsHealthy = false;
            report.UnhealthyReason = $"Memory {report.MemoryUsageMB}MB exceeds {_config.MemoryWarningThresholdMB}MB";
        }
        else if (report.GdiObjectCount > _config.GdiWarningThreshold)
        {
            report.IsHealthy = false;
            report.UnhealthyReason = $"GDI objects {report.GdiObjectCount} exceeds {_config.GdiWarningThreshold}";
        }

        return report;
    }

    private void CheckHeartbeats(HealthReport report)
    {
        var now = DateTime.UtcNow;
        var timeout = TimeSpan.FromSeconds(_config.HeartbeatTimeoutSeconds);

        CheckThreadHeartbeat("CaptureThread", report.CaptureThreadLastHeartbeat, now, timeout);
        CheckThreadHeartbeat("RecognitionThread", report.RecognitionThreadLastHeartbeat, now, timeout);
        CheckThreadHeartbeat("PushWorker", report.PushWorkerLastHeartbeat, now, timeout);
    }

    private void CheckThreadHeartbeat(string name, DateTime? lastBeat, DateTime now, TimeSpan timeout)
    {
        if (lastBeat == null || (now - lastBeat.Value) <= timeout) return;

        _log.Error("WatchDog", $"{name} heartbeat timeout",
            errorCode: name switch
            {
                "CaptureThread" => "E_WDG_001",
                "RecognitionThread" => "E_WDG_002",
                _ => null
            });

        RecoveryActionTriggered?.Invoke(this, $"{name}_TIMEOUT");
    }

    private DateTime? GetHeartbeat(string name)
    {
        lock (_lock)
        {
            return _heartbeats.TryGetValue(name, out var beat) ? beat : null;
        }
    }

    private void OnCircuitBreakerTripped(object? sender, EventArgs e)
    {
        _log.Error("WatchDog", "CPU circuit breaker tripped", errorCode: "E_WDG_003");
        RecoveryActionTriggered?.Invoke(this, "CPU_CIRCUIT_BREAKER");
    }

    private void OnCircuitBreakerReset(object? sender, EventArgs e)
    {
        _log.Info("WatchDog", "CPU circuit breaker reset");
        RecoveryActionTriggered?.Invoke(this, "CPU_CIRCUIT_BREAKER_RESET");
    }
}
