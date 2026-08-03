using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using DouyinMonitor.LogService;
using DouyinMonitor.Shared.DTOs;
using WpfApplication = System.Windows.Application;

namespace DouyinMonitor.UI.ViewModels;

public class AlertHistoryViewModel : INotifyPropertyChanged
{
    private readonly ILogManager _logManager;

    public ObservableCollection<AlertEvent> Alerts { get; } = new();

    public AlertHistoryViewModel(ILogManager logManager)
    {
        _logManager = logManager;
    }

    public void AddAlert(AlertEvent alert)
    {
        WpfApplication.Current?.Dispatcher.Invoke(() =>
        {
            Alerts.Insert(0, alert);
            if (Alerts.Count > 100) Alerts.RemoveAt(Alerts.Count - 1);
        });
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
