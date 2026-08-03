using System.Text.Json;
using System.Text.Json.Serialization;

namespace DouyinMonitor.ConfigService;

/// <summary>
/// Manages application configuration with JSON persistence and validation.
/// </summary>
public class ConfigManager : IConfigManager
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>
    /// Hot-reload events that arrive within this window of our own SaveAsync()
    /// are ignored — they're our own writes coming back through the watcher,
    /// not user edits.
    /// </summary>
    private static readonly TimeSpan SelfWriteSuppressionWindow = TimeSpan.FromSeconds(2);

    private readonly object _lock = new();
    private string _currentPath = "config.json";
    private ConfigWatcher? _watcher;
    private DateTime _lastSavedAtUtc = DateTime.MinValue;

    public AppConfig Config { get; private set; } = new();
    public event EventHandler<AppConfig>? ConfigUpdated;

    public async Task<AppConfig> LoadAsync(string? path = null)
    {
        var filePath = path ?? _currentPath;
        _currentPath = filePath;

        if (!File.Exists(filePath))
        {
            Config = GetDefault();
            await SaveAsync(filePath);
            return Config;
        }

        var json = await File.ReadAllTextAsync(filePath);
        Config = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions) ?? GetDefault();

        // Apply schema migrations (v1.0 → v2.0 etc). If anything moved, persist
        // the upgraded version so future loads are fast paths.
        if (ConfigMigration.Migrate(Config))
        {
            await SaveAsync(filePath);
        }

        return Config;
    }

    public async Task SaveAsync(string? path = null)
    {
        var filePath = path ?? _currentPath;

        // Mark the save time before writing so the watcher's debounce can
        // recognize and ignore the resulting Changed event(s) instead of
        // tearing down and recreating itself.
        lock (_lock)
        {
            _lastSavedAtUtc = DateTime.UtcNow;
        }

        var json = JsonSerializer.Serialize(Config, JsonOptions);
        await File.WriteAllTextAsync(filePath, json);
    }

    public AppConfig GetDefault() => new();

    public List<string> Validate(AppConfig config)
    {
        var errors = new List<string>();

        if (config.Capture.MaxRetries < 0)
            errors.Add("capture.maxRetries must be >= 0");

        if (config.Recognition.TemplateMatchThreshold is < 0.0 or > 1.0)
            errors.Add("recognition.templateMatchThreshold must be between 0.0 and 1.0");

        if (config.Recognition.MultiFrameConfirmCount < 1)
            errors.Add("recognition.multiFrameConfirmCount must be >= 1");

        if (config.Alert.CoolDownSeconds < 0)
            errors.Add("alert.coolDownSeconds must be >= 0");

        if (config.Alert.QueueCapacity < 1)
            errors.Add("alert.queueCapacity must be >= 1");

        return errors;
    }

    public void StartWatching(string? path = null)
    {
        var filePath = path ?? _currentPath;
        _watcher?.Dispose();
        _watcher = new ConfigWatcher(filePath, OnConfigFileChanged);
        _watcher.Start();
    }

    public void StopWatching()
    {
        _watcher?.Dispose();
        _watcher = null;
    }

    private async void OnConfigFileChanged(string filePath)
    {
        await OnConfigFileChangedAsync(filePath);
    }

    private async Task OnConfigFileChangedAsync(string filePath)
    {
        try
        {
            // Debounce: wait for file write to complete
            await Task.Delay(500);

            // If this Changed event arrived right after our own SaveAsync,
            // it's our own write echoing back — drop it instead of letting
            // a stale on-disk read overwrite the in-memory Config.
            lock (_lock)
            {
                if ((DateTime.UtcNow - _lastSavedAtUtc) < SelfWriteSuppressionWindow)
                    return;
            }

            var json = await File.ReadAllTextAsync(filePath);
            var newConfig = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions);
            if (newConfig == null) return;

            ConfigMigration.Migrate(newConfig);

            var errors = Validate(newConfig);
            if (errors.Count > 0) return; // Don't apply invalid config

            lock (_lock)
            {
                Config = newConfig;
            }

            ConfigUpdated?.Invoke(this, Config);
        }
        catch
        {
            // Silently ignore hot-reload errors; keep current config
        }
    }
}
