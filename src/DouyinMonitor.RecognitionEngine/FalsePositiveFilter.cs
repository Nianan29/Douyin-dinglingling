using DouyinMonitor.Shared.DTOs;

namespace DouyinMonitor.RecognitionEngine;

/// <summary>
/// Filters false positives using cooldown periods and similarity clustering.
/// </summary>
public class FalsePositiveFilter
{
    private readonly int _cooldownSeconds;
    private readonly Dictionary<string, DateTime> _lastAlertTimes = new();
    private readonly object _lock = new();

    public FalsePositiveFilter(int cooldownSeconds = 300)
    {
        _cooldownSeconds = cooldownSeconds;
    }

    /// <summary>
    /// Check if an alert type is in its cooldown period. Returns true if it should be suppressed.
    /// </summary>
    public bool IsInCooldown(string alertType)
    {
        lock (_lock)
        {
            if (_lastAlertTimes.TryGetValue(alertType, out var lastTime))
            {
                return (DateTime.UtcNow - lastTime).TotalSeconds < _cooldownSeconds;
            }
            return false;
        }
    }

    /// <summary>
    /// Record that an alert was fired, starting its cooldown period.
    /// </summary>
    public void RecordAlert(string alertType)
    {
        lock (_lock)
        {
            _lastAlertTimes[alertType] = DateTime.UtcNow;
        }
    }

    /// <summary>
    /// Get remaining cooldown time in seconds for an alert type.
    /// </summary>
    public double GetRemainingCooldown(string alertType)
    {
        lock (_lock)
        {
            if (_lastAlertTimes.TryGetValue(alertType, out var lastTime))
            {
                var remaining = _cooldownSeconds - (DateTime.UtcNow - lastTime).TotalSeconds;
                return Math.Max(0, remaining);
            }
            return 0;
        }
    }

    /// <summary>
    /// Clear cooldown for all alert types.
    /// </summary>
    public void ResetAll()
    {
        lock (_lock)
        {
            _lastAlertTimes.Clear();
        }
    }
}
