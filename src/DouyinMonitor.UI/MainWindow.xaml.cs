using System.Windows;
using System.Windows.Media;
using DouyinMonitor.ConfigService;
using WpfUC = System.Windows.Controls.UserControl;
using DouyinMonitor.Core;
using DouyinMonitor.LogService;
using DouyinMonitor.Shared.DTOs;
using DouyinMonitor.UI.Services;
using DouyinMonitor.UI.ViewModels;

namespace DouyinMonitor.UI;

public partial class MainWindow : Window
{
    private readonly MonitorCoordinator _coordinator;
    private readonly IConfigManager _configManager;
    private readonly ILogManager _logManager;
    private readonly AlertSoundService _alertSound;
    private readonly AlertHistoryViewModel _alertHistoryVm;

    // Cached WpfUCs
    private readonly WpfUC _dashboardControl;
    private readonly WpfUC _settingsControl;
    private readonly WpfUC _alertHistoryControl;
    private readonly WpfUC _windowSelectorControl;

    private bool _isMonitoring;
    private int _totalFrames;
    private int _totalAlerts;

    public MainWindow(MonitorCoordinator coordinator, IConfigManager configManager, ILogManager logManager)
    {
        InitializeComponent();

        _coordinator = coordinator;
        _configManager = configManager;
        _logManager = logManager;
        _alertSound = new AlertSoundService(logManager);

        // Subscribe to coordinator events
        _coordinator.CoordinatorStatusChanged += OnCoordinatorStatusChanged;
        _coordinator.GlobalAlertTriggered += OnAlertTriggered;

        // Create ViewModels and WpfUCs
        var dashboardVm = new DashboardViewModel(coordinator, configManager);
        _dashboardControl = new Views.DashboardView { DataContext = dashboardVm };

        var settingsVm = new SettingsViewModel(configManager, logManager);
        _settingsControl = new Views.SettingsView { DataContext = settingsVm };

        _alertHistoryVm = new AlertHistoryViewModel(logManager);
        _alertHistoryControl = new Views.AlertHistoryView { DataContext = _alertHistoryVm };

        var windowSelectorVm = new WindowSelectorViewModel(coordinator, logManager);
        _windowSelectorControl = new Views.WindowSelectorView { DataContext = windowSelectorVm };

        // Default: show dashboard
        ContentArea.Content = _dashboardControl;
    }

    // ---- Navigation ----

    private void BtnDashboard_Click(object sender, RoutedEventArgs e)
        => ContentArea.Content = _dashboardControl;

    private void BtnWindowSelector_Click(object sender, RoutedEventArgs e)
        => ContentArea.Content = _windowSelectorControl;

    private void BtnSettings_Click(object sender, RoutedEventArgs e)
        => ContentArea.Content = _settingsControl;

    private void BtnAlertHistory_Click(object sender, RoutedEventArgs e)
        => ContentArea.Content = _alertHistoryControl;

    // ---- Start/Stop (single authoritative path) ----

    private async void BtnToggleMonitor_Click(object sender, RoutedEventArgs e)
    {
        if (_isMonitoring)
        {
            StopAllMonitoring();
        }
        else
        {
            BtnToggleMonitor.IsEnabled = false;
            try
            {
                await StartMonitoring();
            }
            finally
            {
                BtnToggleMonitor.IsEnabled = true;
            }
        }
    }

    public async Task StartMonitoring()
    {
        try
        {
            // Step 1: Scan windows (fast — no window messages)
            TxtStatus.Text = "🔍 正在扫描窗口...";
            BtnToggleMonitor.IsEnabled = false;
            await Task.Delay(50); // Let UI update

            var windows = await Task.Run(() => WindowDetector.FindTargetWindows());

            if (windows.Count == 0)
            {
                TxtStatus.Text = "未找到直播伴侣窗口，请确认软件已打开";
                return;
            }

            // Filter tiny windows
            var validWindows = windows.Where(w => w.Width > 100 && w.Height > 100).ToList();
            if (validWindows.Count == 0)
            {
                TxtStatus.Text = $"找到 {windows.Count} 个窗口但尺寸太小，已过滤";
                return;
            }

            TxtStatus.Text = $"找到 {validWindows.Count} 个窗口，正在初始化引擎...";
            await Task.Delay(50);

            // Step 2: Start monitoring sessions (OpenCV loads in background via Task.Run)
            int started = 0;
            var errors = new List<string>();

            foreach (var window in validWindows)
            {
                TxtStatus.Text = $"正在启动监控: {window.WindowTitle}...";
                await Task.Delay(50);

                try
                {
                    // Run on background thread — OpenCV template loading blocks on first call
                    var session = await Task.Run(() => _coordinator.StartMonitoringAsync(window));
                    if (session != null)
                        started++;
                }
                catch (Exception ex)
                {
                    errors.Add($"{window.WindowTitle}: {ex.Message}");
                    _logManager.Error("MainWindow", $"StartMonitoringAsync failed: {ex.Message}", exception: ex);
                }
            }

            if (started > 0)
            {
                _isMonitoring = true;
                UpdateButtonState(true);
                TxtStatus.Text = errors.Count == 0
                    ? $"✅ 正在监控 {started} 个窗口"
                    : $"✅ 已启动 {started} 个窗口（{errors.Count} 个失败）";
            }
            else
            {
                TxtStatus.Text = $"❌ 所有窗口启动失败: {string.Join("; ", errors)}";
            }
        }
        catch (Exception ex)
        {
            TxtStatus.Text = $"❌ 启动失败: {ex.Message}";
            _logManager.Error("MainWindow", $"StartMonitoring exception: {ex}", exception: ex);
        }
        finally
        {
            BtnToggleMonitor.IsEnabled = true;
        }
    }

    public void StopAllMonitoring()
    {
        _alertSound.Stop();
        _coordinator.StopAll();
        _isMonitoring = false;
        _totalFrames = 0;
        _totalAlerts = 0;
        UpdateButtonState(false);
        TxtStatus.Text = "监控已停止";
        TxtFrames.Text = "帧数: 0";
        TxtAlerts.Text = "告警: 0";
        TxtAlertInfo.Text = "无告警";
    }

    private void UpdateButtonState(bool monitoring)
    {
        if (monitoring)
        {
            BtnToggleMonitor.Content = "⏹ 停止监控";
            BtnToggleMonitor.Background = new SolidColorBrush(Colors.IndianRed);
        }
        else
        {
            BtnToggleMonitor.Content = "▶ 开始监控";
            BtnToggleMonitor.Background = new SolidColorBrush(Colors.MediumSeaGreen);
        }
    }

    // ---- Status Updates ----

    private void OnCoordinatorStatusChanged(object? sender, string status)
    {
        Dispatcher.Invoke(() =>
        {
            TxtStatus.Text = status;

            // Count active sessions
            var sessionCount = _coordinator.Sessions.Count;
            if (sessionCount > 0 && !_isMonitoring)
            {
                // Monitoring was started from tray icon
                _isMonitoring = true;
                UpdateButtonState(true);
            }
            else if (sessionCount == 0 && _isMonitoring)
            {
                _isMonitoring = false;
                UpdateButtonState(false);
            }

            if (sessionCount > 0)
            {
                var session = _coordinator.Sessions[0];
                _totalFrames = (int)session.Session.TotalFramesCaptured;
                _totalAlerts = (int)session.Session.TotalAlertsTriggered;
                TxtFrames.Text = $"帧数: {_totalFrames}";
                TxtAlerts.Text = $"告警: {_totalAlerts}";
            }
        });
    }

    private void OnAlertTriggered(object? sender, AlertEvent alert)
    {
        Dispatcher.Invoke(() =>
        {
            _alertSound.Start();
            _totalAlerts++;
            TxtAlerts.Text = $"告警: {_totalAlerts}";
            TxtAlertInfo.Text = $"⚠ 最新告警: {alert.AlertType}";
            _alertHistoryVm.AddAlert(alert);
        });
    }
}
