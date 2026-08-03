using DouyinMonitor.ConfigService;
using DouyinMonitor.LogService;
using DouyinMonitor.Shared.DTOs;
using DouyinMonitor.Shared.Enums;

namespace DouyinMonitor.AlertEngine;

/// <summary>
/// Full alert state machine implementation:
/// IDLE → SUSPICIOUS → CONFIRMED → ALERTING → PUSHING → PUSHED/FAILED → WAITING → RESOLVED → IDLE
/// </summary>
public class AlertStateMachine : IAlertEngine
{
    private readonly ILogManager _log;
    private readonly AlertConfig _config;
    private readonly object _lock = new();
    private AlertStatus _currentStatus = AlertStatus.Idle;
    private AlertEvent? _currentAlert;
    private DateTime _stateEnteredAt = DateTime.UtcNow;

    public AlertStatus CurrentStatus
    {
        get { lock (_lock) return _currentStatus; }
    }

    public event EventHandler<AlertEvent>? AlertConfirmed;

    public AlertStateMachine(AppConfig config, ILogManager log)
    {
        _config = config.Alert;
        _log = log;
        _log.Info("AlertEngine", "State machine initialized");
    }

    public void ProcessAlert(AlertEvent alertEvent)
    {
        EventHandler<AlertEvent>? handlerToFire = null;

        lock (_lock)
        {
            switch (_currentStatus)
            {
                case AlertStatus.Idle:
                case AlertStatus.Suspicious:
                    // RecognitionEngine already performed multi-frame confirmation
                    // and FalsePositiveFilter cooldown. The state machine here
                    // only mirrors progress and dispatches the event.
                    _currentAlert = alertEvent;
                    TransitionTo(AlertStatus.Confirmed);
                    _log.Info("AlertEngine", $"Confirmed: {alertEvent.AlertType}",
                        traceId: alertEvent.TraceId);
                    TransitionTo(AlertStatus.Alerting);
                    _log.Info("AlertEngine", $"Alerting: {alertEvent.AlertType}",
                        traceId: alertEvent.TraceId);
                    // Capture handler outside lock to prevent deadlock
                    handlerToFire = AlertConfirmed;
                    break;

                case AlertStatus.Confirmed:
                case AlertStatus.Alerting:
                case AlertStatus.Pushing:
                case AlertStatus.Retrying:
                    // Already handling an alert in this short window — deduplicate.
                    // (Real cooldown is enforced by FalsePositiveFilter upstream.)
                    _log.Warn("AlertEngine",
                        $"Suppressed duplicate alert during {_currentStatus}: {alertEvent.AlertType}",
                        errorCode: "E_ALT_001", traceId: alertEvent.TraceId);
                    break;

                case AlertStatus.Pushed:
                case AlertStatus.Failed:
                case AlertStatus.Waiting:
                case AlertStatus.Resolved:
                    // Stale terminal state — return to Idle and re-process.
                    TransitionTo(AlertStatus.Idle);
                    _currentAlert = null;
                    goto case AlertStatus.Idle;
            }
        }

        // Fire event OUTSIDE the lock to prevent deadlock if subscriber calls back.
        handlerToFire?.Invoke(this, alertEvent);

        // Reset to Idle so a future genuine alert (post-FPF cooldown) can fire
        // again — but ONLY if the handler didn't transition the state itself.
        // A subscriber that called UpdateStatus(Pushing) from inside the handler
        // is taking ownership of the state, and we must not stomp that.
        if (handlerToFire != null)
        {
            lock (_lock)
            {
                if (_currentStatus == AlertStatus.Alerting)
                {
                    TransitionTo(AlertStatus.Idle);
                    _currentAlert = null;
                }
            }
        }
    }

    public void UpdateStatus(AlertStatus newStatus)
    {
        lock (_lock)
        {
            TransitionTo(newStatus);
        }
    }

    public void Reset()
    {
        lock (_lock)
        {
            TransitionTo(AlertStatus.Idle);
            _currentAlert = null;
            _log.Info("AlertEngine", "State machine reset to Idle");
        }
    }

    private void TransitionTo(AlertStatus newStatus)
    {
        if (_currentStatus == newStatus) return;

        var oldStatus = _currentStatus;
        _currentStatus = newStatus;
        _stateEnteredAt = DateTime.UtcNow;

        _log.Info("AlertEngine",
            $"State transition: {oldStatus} → {newStatus}");
    }
}
