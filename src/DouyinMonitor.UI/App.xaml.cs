using System.Windows;
using DouyinMonitor.Core;
using DouyinMonitor.UI.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using WpfApplication = System.Windows.Application;

namespace DouyinMonitor.UI;

public partial class App : WpfApplication
{
    private IHost? _host;
    private TrayService? _trayService;
    private MainWindow? _mainWindow;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _host = ServiceHost.Build(e.Args);

        var logManager = _host.Services.GetRequiredService<DouyinMonitor.LogService.ILogManager>();
        DouyinMonitor.LogService.CrashReporter.Initialize(logManager);

        var configManager = _host.Services.GetRequiredService<DouyinMonitor.ConfigService.IConfigManager>();
        await configManager.LoadAsync();
        configManager.StartWatching();

        await logManager.InitializeDatabaseAsync();

        var coordinator = _host.Services.GetRequiredService<MonitorCoordinator>();

        _mainWindow = new MainWindow(coordinator, configManager, logManager);
        _trayService = new TrayService(_host.Services, _mainWindow);

        // Pre-warm OpenCvSharp native libraries on a background thread
        // to avoid UI freeze on first Cv2.ImRead call (which lazily loads native DLLs)
        _ = Task.Run(() =>
        {
            try
            {
                // Touch OpenCvSharp to force native DLL loading off the UI thread
                using var dummy = new OpenCvSharp.Mat(1, 1, OpenCvSharp.MatType.CV_8UC1);
                logManager.Info("App", "OpenCV native libraries pre-warmed");
            }
            catch (Exception ex)
            {
                logManager.Warn("App", $"OpenCV pre-warm failed: {ex.Message}");
            }
        });

        if (!configManager.Config.Application.StartMinimized)
            _mainWindow.Show();

        _mainWindow.Closing += (s, args) =>
        {
            if (configManager.Config.Application.CloseToTray)
            {
                args.Cancel = true;
                _mainWindow.Hide();
            }
        };
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _trayService?.Dispose();
        _host?.Dispose();
        base.OnExit(e);
    }
}
