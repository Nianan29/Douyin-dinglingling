using DouyinMonitor.Shared.DTOs;

namespace DouyinMonitor.RecognitionEngine;

/// <summary>
/// Confirms detections across multiple consecutive frames to eliminate transient false positives.
/// </summary>
public class MultiFrameStabilizer
{
    private readonly int _confirmCount;
    private readonly Dictionary<string, int> _hitCounters = new();
    private readonly Dictionary<string, DateTime> _lastSeen = new();
    private readonly object _lock = new();

    public MultiFrameStabilizer(int confirmCount = 3)
    {
        _confirmCount = confirmCount;
    }

    /// <summary>
    /// Process a recognition result. Returns true if the alert type is confirmed across N frames.
    /// </summary>
    public bool Confirm(string alertType)
    {
        lock (_lock)
        {
            var now = DateTime.UtcNow;

            // Reset counter if last seen more than 1 second ago (frames not consecutive)
            if (_lastSeen.TryGetValue(alertType, out var lastSeen))
            {
                if ((now - lastSeen).TotalMilliseconds > 1500)
                {
                    _hitCounters[alertType] = 0;
                }
            }

            _lastSeen[alertType] = now;

            if (!_hitCounters.ContainsKey(alertType))
                _hitCounters[alertType] = 0;

            _hitCounters[alertType]++;
            return _hitCounters[alertType] >= _confirmCount;
        }
    }

    /// <summary>
    /// Reset all counters. Called when monitoring returns to idle.
    /// </summary>
    public void ResetAll()
    {
        lock (_lock)
        {
            _hitCounters.Clear();
            _lastSeen.Clear();
        }
    }

    /// <summary>
    /// Reset counter for a specific alert type.
    /// </summary>
    public void Reset(string alertType)
    {
        lock (_lock)
        {
            _hitCounters.Remove(alertType);
            _lastSeen.Remove(alertType);
        }
    }

    public int GetHitCount(string alertType)
    {
        lock (_lock)
        {
            return _hitCounters.GetValueOrDefault(alertType, 0);
        }
    }
}
