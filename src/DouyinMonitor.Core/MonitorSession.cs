using DouyinMonitor.AlertEngine;
using DouyinMonitor.LogService;
using DouyinMonitor.PushService;
using DouyinMonitor.RecognitionEngine;
using DouyinMonitor.Shared.DTOs;
using DouyinMonitor.Shared.Enums;
using DouyinMonitor.WatchDog;
using DouyinMonitor.WeChatAutomation;
using OpenCvSharp;
using SessionState = DouyinMonitor.Shared.DTOs.MonitorSession;

namespace DouyinMonitor.Core;

/// <summary>
/// Concrete implementation of a monitoring session for one target window.
/// Orchestrates: Capture → Recognition → Alert → Push pipeline.
/// </summary>
public class MonitorSession : IMonitorSession
{
    private readonly CaptureEngine.CaptureEngine _captureEngine;
    private readonly RecognitionEngine.RecognitionEngine _recognitionEngine;
    private readonly AlertStateMachine _alertEngine;
    private readonly PushService.PushService _pushService;
    private readonly AutomationOrchestrator _automation;
    private readonly IWatchDogService? _watchDog;
    private readonly ILogManager _log;
    private readonly bool _debugFramesEnabled;
    private CancellationTokenSource? _cts;
    private Task? _captureLoopTask;

    public SessionState Session { get; }
    public string ActiveBackend => _captureEngine.ActiveBackend?.Name ?? "N/A";
    public event EventHandler<AlertEvent>? AlertTriggered;
    public event EventHandler<string>? StatusChanged;

    public MonitorSession(
        SessionState sessionState,
        CaptureEngine.CaptureEngine captureEngine,
        RecognitionEngine.RecognitionEngine recognitionEngine,
        AlertStateMachine alertEngine,
        PushService.PushService pushService,
        AutomationOrchestrator automation,
        IWatchDogService? watchDog,
        ILogManager log,
        bool debugFramesEnabled = false)
    {
        Session = sessionState;
        _captureEngine = captureEngine;
        _recognitionEngine = recognitionEngine;
        _alertEngine = alertEngine;
        _pushService = pushService;
        _automation = automation;
        _watchDog = watchDog;
        _log = log;
        _debugFramesEnabled = debugFramesEnabled;

        _alertEngine.AlertConfirmed += OnAlertConfirmed;
    }

    public Task StartAsync(CancellationToken ct)
    {
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _captureLoopTask = Task.Run(() => CaptureLoop(_cts.Token), _cts.Token);
        _log.Info("MonitorSession", $"Session started for window: {Session.TargetWindow?.WindowTitle}");
        StatusChanged?.Invoke(this, "Started");
        return Task.CompletedTask;
    }

    private async Task CaptureLoop(CancellationToken ct)
    {
        _log.Info("MonitorSession", "Capture loop started");
        var lastReportFrame = 0L;

        while (!ct.IsCancellationRequested)
        {
            try
            {
                _watchDog?.RegisterHeartbeat("CaptureThread");

                var frame = _captureEngine.Capture();

                if (frame != null)
                {
                    Session.TotalFramesCaptured++;

                    var alert = _recognitionEngine.Process(frame);
                    if (alert != null)
                    {
                        _alertEngine.ProcessAlert(alert);
                    }

                    // Periodic heartbeat log every 30 frames for diagnostics
                    if (Session.TotalFramesCaptured - lastReportFrame >= 30)
                    {
                        lastReportFrame = Session.TotalFramesCaptured;
                        _log.Info("MonitorSession",
                            $"Capture alive: {Session.TotalFramesCaptured} frames, " +
                            $"backend={_captureEngine.ActiveBackend?.Name}, " +
                            $"templates={_recognitionEngine.TemplateMatcher.TemplateCount}");

                        // Save a debug screenshot every 30 frames so the user can see
                        // what the capture looks like vs the templates in templates/.
                        // Gated by config: only writes when debug logging is enabled.
                        if (_debugFramesEnabled)
                            SaveDebugFrame(frame);
                    }
                }
                else
                {
                    // Frame capture failed — log once per 30 consecutive failures
                    if (Session.TotalFramesCaptured == lastReportFrame)
                    {
                        lastReportFrame = Session.TotalFramesCaptured;
                        _log.Warn("MonitorSession",
                            "Frame capture returned null — window may be minimized or obscured");
                    }
                }

                _watchDog?.RegisterHeartbeat("RecognitionThread");

                var delay = _captureEngine.Policy.CurrentIntervalMs;
                await Task.Delay(delay, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _log.Error("MonitorSession", $"Capture loop error: {ex.Message}",
                    exception: ex);
                await Task.Delay(1000, ct);
            }
        }

        _log.Info("MonitorSession", "Capture loop stopped");
    }

    /// <summary>
    /// Save a debug frame to disk for comparing against templates.
    /// Written to screenshots/ relative to the executable.
    /// </summary>
    private static void SaveDebugFrame(CaptureFrame frame)
    {
        try
        {
            var dir = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory, "screenshots");
            Directory.CreateDirectory(dir);

            // Convert BGRA32 byte array → OpenCV Mat → PNG
            using var mat = Mat.FromPixelData(
                frame.Height, frame.Width, MatType.CV_8UC4, frame.PixelData);

            var debugFile = Path.Combine(dir, "debug_latest.png");
            Cv2.ImWrite(debugFile, mat);

            // Also save a timestamped copy (keep last 5)
            var tsFile = Path.Combine(dir,
                $"debug_{DateTime.Now:HHmmss}.png");
            Cv2.ImWrite(tsFile, mat);

            // Clean old debug frames
            CleanOldDebugFrames(dir, 5);
        }
        catch
        {
            // Never let screenshot saving crash the capture loop
        }
    }

    private static void CleanOldDebugFrames(string dir, int keep)
    {
        try
        {
            var files = Directory.GetFiles(dir, "debug_*.png")
                .OrderByDescending(f => f)
                .Skip(keep);
            foreach (var f in files)
            {
                try { File.Delete(f); } catch { }
            }
        }
        catch { }
    }

    private async void OnAlertConfirmed(object? sender, AlertEvent alert)
    {
        try
        {
            _watchDog?.RegisterHeartbeat("AlertEngine");

            Session.TotalAlertsTriggered++;
            Session.LastAlertAt = DateTime.UtcNow;
            Session.CurrentAlertStatus = AlertStatus.Alerting;

            AlertTriggered?.Invoke(this, alert);

            await _pushService.EnqueueAlertAsync(alert);

            // Fire-and-forget WeChat automation (does not block pipeline)
            _automation.Execute(alert);

            StatusChanged?.Invoke(this, $"Alert: {alert.AlertType}");
        }
        catch (Exception ex)
        {
            _log.Error("MonitorSession", $"Error handling alert confirmation: {ex.Message}",
                exception: ex, traceId: alert.TraceId);
        }
    }

    public void UpdateAlertStatus(AlertStatus status)
    {
        Session.CurrentAlertStatus = status;
        _captureEngine.UpdatePolicy(status);
        _alertEngine.UpdateStatus(status);

        if (status == AlertStatus.Idle)
            _recognitionEngine.Reset();

        StatusChanged?.Invoke(this, $"Status: {status}");
    }

    public void Stop()
    {
        _cts?.Cancel();
        Session.IsActive = false;
        _log.Info("MonitorSession", $"Session stopped: {Session.TargetWindow?.WindowTitle}");
        StatusChanged?.Invoke(this, "Stopped");
    }
}
