using DouyinMonitor.Shared.DTOs;

namespace DouyinMonitor.WatchDog;

public interface IWatchDogService
{
    HealthReport LatestReport { get; }
    event EventHandler<HealthReport>? HealthReportGenerated;
    event EventHandler<string>? RecoveryActionTriggered;
    Task StartAsync(CancellationToken ct);
    void RegisterHeartbeat(string threadName);
    void Stop();
}
