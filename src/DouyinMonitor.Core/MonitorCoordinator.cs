using DouyinMonitor.AlertEngine;
using DouyinMonitor.CaptureEngine;
using DouyinMonitor.ConfigService;
using DouyinMonitor.LogService;
using DouyinMonitor.PushService;
using DouyinMonitor.RecognitionEngine;
using DouyinMonitor.Shared.DTOs;
using DouyinMonitor.WatchDog;
using DouyinMonitor.WeChatAutomation;
using SessionState = DouyinMonitor.Shared.DTOs.MonitorSession;

namespace DouyinMonitor.Core;

/// <summary>
/// Top-level coordinator that manages all monitoring sessions and services.
/// This is the main entry point for the Core layer.
/// </summary>
public class MonitorCoordinator : IDisposable
{
    private readonly IConfigManager _configManager;
    private readonly ILogManager _logManager;
    private readonly IWatchDogService? _watchDog;
    private readonly PushService.PushService _pushService;
    private readonly AutomationOrchestrator _automation;
    private readonly List<MonitorSession> _sessions = new();
    private readonly HashSet<long> _monitoredHandles = new();
    private bool _disposed;
    private bool _servicesStarted;

    public IReadOnlyList<MonitorSession> Sessions => _sessions;
    public bool IsRunning { get; private set; }

    public event EventHandler<AlertEvent>? GlobalAlertTriggered;
    public event EventHandler<string>? CoordinatorStatusChanged;

    public MonitorCoordinator(
        IConfigManager configManager,
        ILogManager logManager,
        IWatchDogService? watchDog)
    {
        _configManager = configManager;
        _logManager = logManager;
        _watchDog = watchDog;

        // Initialize push service (shared across all sessions)
        _pushService = new PushService.PushService(_configManager.Config, _logManager);

        // Initialize automation orchestrator
        var waCfg = _configManager.Config.WeChatAutomation;
        _logManager.Info("MonitorCoordinator",
            $"WeChatAutomation config: Enabled={waCfg.Enabled}, " +
            $"ContactName='{waCfg.ContactName}', CallType='{waCfg.CallType}'");
        _automation = new AutomationOrchestrator(waCfg, _logManager);

        _logManager.Info("MonitorCoordinator", "Coordinator initialized");
    }

    /// <summary>
    /// Start monitoring a specific window.
    /// Automatically starts services if not already started.
    /// Skips windows that are already being monitored.
    /// </summary>
    public async Task<MonitorSession?> StartMonitoringAsync(WindowInfo window, CancellationToken ct = default)
    {
        // Start services if not already started
        if (!_servicesStarted)
        {
            await StartServicesAsync(ct);
        }

        // Skip if this window is already being monitored
        if (_monitoredHandles.Contains(window.Handle))
        {
            _logManager.Warn("MonitorCoordinator",
                $"Window already monitored, skipping: {window.WindowTitle} (handle={window.Handle:X})");
            return null;
        }

        var config = _configManager.Config;

        // Create engines for this session
        var captureEngine = new CaptureEngine.CaptureEngine(config, _logManager);
        var recognitionEngine = new RecognitionEngine.RecognitionEngine(config, _logManager);
        var alertEngine = new AlertStateMachine(config, _logManager);

        // Initialize capture for this window
        if (!captureEngine.Initialize(new IntPtr(window.Handle)))
        {
            _logManager.Error("MonitorCoordinator",
                $"Failed to initialize capture for window: {window.WindowTitle}",
                errorCode: "E_CAP_002");
            throw new InvalidOperationException("Capture engine initialization failed");
        }

        var sessionState = new SessionState
        {
            TargetWindow = window
        };

        var session = new MonitorSession(
            sessionState, captureEngine, recognitionEngine, alertEngine,
            _pushService, _automation, _watchDog, _logManager,
            debugFramesEnabled: IsDebugLogLevel(config.Logging.MinimumLevel));

        session.AlertTriggered += OnAlertTriggered;
        session.StatusChanged += OnSessionStatusChanged;

        _sessions.Add(session);
        _monitoredHandles.Add(window.Handle);
        await session.StartAsync(ct);

        IsRunning = true;

        _logManager.Info("MonitorCoordinator",
            $"Monitoring started: {window.WindowTitle} ({window.WindowId})");

        return session;
    }

    /// <summary>
    /// Start all services (push worker, watchdog, etc).
    /// Idempotent — safe to call multiple times.
    /// </summary>
    public async Task StartServicesAsync(CancellationToken ct = default)
    {
        if (_servicesStarted)
        {
            _logManager.Info("MonitorCoordinator", "Services already started, skipping");
            return;
        }

        await _pushService.StartAsync(ct);

        if (_watchDog != null)
            await _watchDog.StartAsync(ct);

        _servicesStarted = true;
        CoordinatorStatusChanged?.Invoke(this, "All services started");
        _logManager.Info("MonitorCoordinator", "All services started");
    }

    /// <summary>
    /// Stop a specific monitoring session.
    /// </summary>
    public void StopMonitoring(MonitorSession session)
    {
        session.Stop();
        session.AlertTriggered -= OnAlertTriggered;
        session.StatusChanged -= OnSessionStatusChanged;
        _monitoredHandles.Remove(session.Session.TargetWindow?.Handle ?? 0);
        _sessions.Remove(session);
    }

    /// <summary>
    /// Stop all sessions and services.
    /// </summary>
    public void StopAll()
    {
        foreach (var session in _sessions.ToList())
        {
            session.AlertTriggered -= OnAlertTriggered;
            session.StatusChanged -= OnSessionStatusChanged;
            session.Stop();
        }
        _sessions.Clear();
        _monitoredHandles.Clear();

        _watchDog?.Stop();

        _servicesStarted = false;
        IsRunning = false;
        CoordinatorStatusChanged?.Invoke(this, "All services stopped");
        _logManager.Info("MonitorCoordinator", "All services stopped");
    }

    private void OnAlertTriggered(object? sender, AlertEvent alert)
    {
        GlobalAlertTriggered?.Invoke(this, alert);
    }

    private void OnSessionStatusChanged(object? sender, string status)
    {
        CoordinatorStatusChanged?.Invoke(this, status);
    }

    /// <summary>True when the configured log level is Debug or Trace/Verbose.</summary>
    private static bool IsDebugLogLevel(string? level)
    {
        if (string.IsNullOrEmpty(level)) return false;
        var l = level.ToLowerInvariant();
        return l == "debug" || l == "trace" || l == "verbose";
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        StopAll();
        _pushService.Dispose();
    }
}
