using System.ComponentModel;
using System.Runtime.CompilerServices;
using DouyinMonitor.ConfigService;
using DouyinMonitor.Core;
using WpfApp = System.Windows.Application;

namespace DouyinMonitor.UI.ViewModels;

public class DashboardViewModel : INotifyPropertyChanged
{
    private readonly MonitorCoordinator _coordinator;
    private string _monitoringStatus = "未启动";
    private string _activeWindows = "0";
    private string _currentBackend = "N/A";

    public DashboardViewModel(MonitorCoordinator coordinator, IConfigManager configManager)
    {
        _coordinator = coordinator;
        AppVersion = "v1.0.0-mvp";
        ConfigVersion = configManager.Config.Version;
        // Template count is set by RecognitionEngine when templates are loaded
        TemplateCount = 0;

        _coordinator.CoordinatorStatusChanged += (_, status) =>
        {
            WpfApp.Current?.Dispatcher.Invoke(() =>
            {
                MonitoringStatus = status;
                // Update live metrics
                ActiveWindows = _coordinator.Sessions.Count.ToString();
                if (_coordinator.Sessions.Count > 0)
                {
                    CurrentBackend = _coordinator.Sessions[0].ActiveBackend;
                }
                else
                {
                    CurrentBackend = "N/A";
                }
            });
        };
    }

    public string MonitoringStatus
    {
        get => _monitoringStatus;
        set { _monitoringStatus = value; OnPropertyChanged(); }
    }

    public string ActiveWindows
    {
        get => _activeWindows;
        set { _activeWindows = value; OnPropertyChanged(); }
    }

    public string CurrentBackend
    {
        get => _currentBackend;
        set { _currentBackend = value; OnPropertyChanged(); }
    }

    public string AppVersion { get; }
    public string ConfigVersion { get; }
    public int TemplateCount { get; }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
