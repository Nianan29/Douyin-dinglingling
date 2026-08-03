using DouyinMonitor.AlertEngine;
using DouyinMonitor.ConfigService;
using DouyinMonitor.LogService;
using DouyinMonitor.WatchDog;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace DouyinMonitor.Core;

/// <summary>
/// Configures the .NET Generic Host with dependency injection for all services.
/// </summary>
public static class ServiceHost
{
    /// <summary>
    /// Build and return a configured IHost with all services registered.
    /// </summary>
    public static IHost Build(string[]? args = null)
    {
        return Host.CreateDefaultBuilder(args ?? Array.Empty<string>())
            .ConfigureServices((context, services) =>
            {
                // Config
                services.AddSingleton<IConfigManager, ConfigManager>();

                // Logging
                services.AddSingleton<ILogManager>(sp =>
                {
                    var cfg = sp.GetRequiredService<IConfigManager>().Config;
                    return new LogManager(
                        cfg.Logging.FilePath,
                        GetSerilogLevel(cfg.Logging.MinimumLevel));
                });

                // WatchDog
                services.AddSingleton<IWatchDogService>(sp =>
                {
                    var cfg = sp.GetRequiredService<IConfigManager>().Config;
                    var log = sp.GetRequiredService<ILogManager>();
                    return new WatchDogService(cfg, log);
                });

                // Core coordinator
                services.AddSingleton<MonitorCoordinator>(sp =>
                {
                    var configManager = sp.GetRequiredService<IConfigManager>();
                    var log = sp.GetRequiredService<ILogManager>();
                    var wd = sp.GetRequiredService<IWatchDogService>();
                    return new MonitorCoordinator(configManager, log, wd);
                });
            })
            .Build();
    }

    private static Serilog.Events.LogEventLevel GetSerilogLevel(string level)
    {
        return level.ToLowerInvariant() switch
        {
            "trace" => Serilog.Events.LogEventLevel.Verbose,
            "debug" => Serilog.Events.LogEventLevel.Debug,
            "information" => Serilog.Events.LogEventLevel.Information,
            "warning" => Serilog.Events.LogEventLevel.Warning,
            "error" => Serilog.Events.LogEventLevel.Error,
            "fatal" => Serilog.Events.LogEventLevel.Fatal,
            _ => Serilog.Events.LogEventLevel.Information
        };
    }
}
