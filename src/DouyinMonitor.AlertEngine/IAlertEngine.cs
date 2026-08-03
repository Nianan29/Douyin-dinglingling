using DouyinMonitor.Shared.DTOs;
using DouyinMonitor.Shared.Enums;

namespace DouyinMonitor.AlertEngine;

public interface IAlertEngine
{
    AlertStatus CurrentStatus { get; }
    event EventHandler<AlertEvent>? AlertConfirmed;
    void ProcessAlert(AlertEvent alertEvent);
    void UpdateStatus(AlertStatus newStatus);
    void Reset();
}
