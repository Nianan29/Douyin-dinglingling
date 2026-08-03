namespace DouyinMonitor.ConfigService;

/// <summary>
/// Interface for configuration management.
/// </summary>
public interface IConfigManager
{
    /// <summary>Current application configuration.</summary>
    AppConfig Config { get; }

    /// <summary>Fired when configuration is updated (hot-reload).</summary>
    event EventHandler<AppConfig>? ConfigUpdated;

    /// <summary>Load configuration from disk.</summary>
    Task<AppConfig> LoadAsync(string? path = null);

    /// <summary>Save current configuration to disk.</summary>
    Task SaveAsync(string? path = null);

    /// <summary>Get the default configuration.</summary>
    AppConfig GetDefault();

    /// <summary>Validate configuration.</summary>
    List<string> Validate(AppConfig config);

    /// <summary>Start watching config file for changes (hot-reload).</summary>
    void StartWatching(string? path = null);

    /// <summary>Stop watching config file.</summary>
    void StopWatching();
}
