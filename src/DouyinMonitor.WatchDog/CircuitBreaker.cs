namespace DouyinMonitor.WatchDog;

/// <summary>
/// CPU circuit breaker. Triggers when CPU exceeds threshold for a sustained duration.
/// </summary>
public class CircuitBreaker
{
    private readonly double _cpuThreshold;
    private readonly int _durationSeconds;
    private DateTime? _overThresholdSince;
    private bool _isActive;

    public bool IsActive => _isActive;
    public event EventHandler? Tripped;
    public event EventHandler? Reset;

    public CircuitBreaker(double cpuThreshold = 80.0, int durationSeconds = 60)
    {
        _cpuThreshold = cpuThreshold;
        _durationSeconds = durationSeconds;
    }

    public void Update(double currentCpuPercent)
    {
        if (currentCpuPercent > _cpuThreshold)
        {
            _overThresholdSince ??= DateTime.UtcNow;

            if (!_isActive &&
                (DateTime.UtcNow - _overThresholdSince.Value).TotalSeconds >= _durationSeconds)
            {
                _isActive = true;
                Tripped?.Invoke(this, EventArgs.Empty);
            }
        }
        else
        {
            if (_isActive && currentCpuPercent < _cpuThreshold * 0.7)
            {
                _isActive = false;
                _overThresholdSince = null;
                Reset?.Invoke(this, EventArgs.Empty);
            }
            else if (currentCpuPercent < _cpuThreshold)
            {
                _overThresholdSince = null;
            }
        }
    }
}
