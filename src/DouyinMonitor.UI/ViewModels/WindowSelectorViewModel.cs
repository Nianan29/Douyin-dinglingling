using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using DouyinMonitor.Core;
using DouyinMonitor.LogService;
using DouyinMonitor.Shared.DTOs;

namespace DouyinMonitor.UI.ViewModels;

public class WindowSelectorViewModel : INotifyPropertyChanged
{
    private readonly MonitorCoordinator _coordinator;
    private readonly ILogManager _logManager;
    private string _statusText = "点击刷新扫描可用窗口";

    public ObservableCollection<WindowInfo> Windows { get; } = new();
    public ICommand RefreshCommand { get; }

    public string StatusText
    {
        get => _statusText;
        set { _statusText = value; OnPropertyChanged(); }
    }

    public WindowSelectorViewModel(MonitorCoordinator coordinator, ILogManager logManager)
    {
        _coordinator = coordinator;
        _logManager = logManager;

        RefreshCommand = new RelayCommand(Refresh);
    }

    private void Refresh()
    {
        Windows.Clear();
        var found = WindowDetector.FindTargetWindows();

        // Filter: only include windows with reasonable size (exclude tiny overlays)
        foreach (var window in found.Where(w => w.Width > 100 && w.Height > 100))
            Windows.Add(window);

        StatusText = found.Count > 0
            ? $"找到 {found.Count} 个窗口（已过滤 {found.Count - Windows.Count} 个）"
            : "未找到直播伴侣窗口，请确认软件已打开";
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
