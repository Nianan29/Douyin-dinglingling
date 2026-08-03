namespace DouyinMonitor.Shared.DTOs;

/// <summary>
/// Health report generated periodically by the WatchDog service.
/// </summary>
public class HealthReport
{
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    // Thread heartbeats
    public DateTime? CaptureThreadLastHeartbeat { get; set; }
    public DateTime? RecognitionThreadLastHeartbeat { get; set; }
    public DateTime? PushWorkerLastHeartbeat { get; set; }
    public DateTime? WatchDogLastHeartbeat { get; set; }

    // Resource usage
    public double CpuUsagePercent { get; set; }
    public long MemoryUsageMB { get; set; }
    public int GdiObjectCount { get; set; }
    public int ThreadCount { get; set; }

    // Queue status
    public int AlertQueueLength { get; set; }
    public int AlertQueueDroppedCount { get; set; }

    // Circuit breaker
    public bool IsCpuCircuitBreakerActive { get; set; }

    // Overall health
    public bool IsHealthy { get; set; } = true;
    public string? UnhealthyReason { get; set; }
}
