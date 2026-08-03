using System.Drawing;
using System.IO;
using Microsoft.Extensions.DependencyInjection;
using WpfApp = System.Windows.Application;

namespace DouyinMonitor.UI.Services;

public class TrayService : IDisposable
{
    private readonly IServiceProvider _services;
    private readonly MainWindow _mainWindow;
    private NotifyIcon? _notifyIcon;
    private bool _disposed;

    public TrayService(IServiceProvider services, MainWindow mainWindow)
    {
        _services = services;
        _mainWindow = mainWindow;

        var iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app.ico");
        Icon? icon;
        try
        {
            icon = File.Exists(iconPath) ? new Icon(iconPath) : SystemIcons.Application;
        }
        catch
        {
            icon = SystemIcons.Application;
        }

        _notifyIcon = new NotifyIcon
        {
            Icon = icon,
            Text = "抖音直播伴侣监控",
            Visible = true
        };

        _notifyIcon.ContextMenuStrip = new ContextMenuStrip();
        _notifyIcon.ContextMenuStrip.Items.Add("显示主窗口", null, ShowMainWindow!);
        _notifyIcon.ContextMenuStrip.Items.Add("开始监控", null, StartMonitoring!);
        _notifyIcon.ContextMenuStrip.Items.Add("停止监控", null, StopMonitoring!);
        _notifyIcon.ContextMenuStrip.Items.Add(new ToolStripSeparator());
        _notifyIcon.ContextMenuStrip.Items.Add("退出", null, ExitApplication!);

        _notifyIcon.DoubleClick += ShowMainWindow!;
    }

    private void ShowMainWindow(object? sender, EventArgs e)
    {
        _mainWindow.Show();
        _mainWindow.WindowState = System.Windows.WindowState.Normal;
        _mainWindow.Activate();
    }

    private async void StartMonitoring(object? sender, EventArgs e)
    {
        await _mainWindow.StartMonitoring();
    }

    private void StopMonitoring(object? sender, EventArgs e)
    {
        _mainWindow.StopAllMonitoring();
        _notifyIcon!.Text = "抖音直播伴侣监控 - 已停止";
    }

    private void ExitApplication(object? sender, EventArgs e)
    {
        _mainWindow.StopAllMonitoring();
        _notifyIcon!.Visible = false;
        WpfApp.Current.Shutdown();
    }

    public void SetMonitoringText(string text)
    {
        if (_notifyIcon != null) _notifyIcon.Text = text;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _notifyIcon?.Dispose();
    }
}
