using DouyinMonitor.Shared;
using DouyinMonitor.Shared.Enums;

namespace DouyinMonitor.CaptureEngine;

/// <summary>
/// Manages capture frequency based on monitoring state.
/// Implements adaptive frame rate from the requirements document.
/// </summary>
public class CapturePolicy
{
    private readonly int _normalMs;
    private readonly int _suspiciousMs;
    private readonly int _confirmedMs;

    public int CurrentIntervalMs { get; private set; }

    public CapturePolicy(int normalMs = 1000, int suspiciousMs = 200, int confirmedMs = 2000)
    {
        _normalMs = normalMs;
        _suspiciousMs = suspiciousMs;
        _confirmedMs = confirmedMs;
        CurrentIntervalMs = normalMs;
    }

    /// <summary>
    /// Update capture frequency based on alert status.
    /// </summary>
    public void Update(AlertStatus status)
    {
        CurrentIntervalMs = status switch
        {
            AlertStatus.Idle => _normalMs,
            AlertStatus.Suspicious => _suspiciousMs,
            AlertStatus.Confirmed => _confirmedMs,
            AlertStatus.Alerting => _confirmedMs,
            AlertStatus.Waiting => _confirmedMs,
            _ => _normalMs
        };
    }

    /// <summary>
    /// Activate slow mode for CPU circuit breaker.
    /// </summary>
    public void ActivateCircuitBreaker()
    {
        CurrentIntervalMs = Constants.CircuitBreakerCaptureIntervalMs;
    }

    /// <summary>
    /// Reset to normal frequency.
    /// </summary>
    public void Reset()
    {
        CurrentIntervalMs = _normalMs;
    }
}
