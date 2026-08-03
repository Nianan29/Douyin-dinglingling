namespace DouyinMonitor.ConfigService;

/// <summary>
/// Watches the config file for changes and triggers hot-reload.
/// </summary>
public class ConfigWatcher : IDisposable
{
    private readonly string _filePath;
    private readonly Action<string> _onChanged;
    private FileSystemWatcher? _watcher;
    private bool _disposed;

    public ConfigWatcher(string filePath, Action<string> onChanged)
    {
        _filePath = Path.GetFullPath(filePath);
        _onChanged = onChanged;
    }

    public void Start()
    {
        var directory = Path.GetDirectoryName(_filePath);
        var fileName = Path.GetFileName(_filePath);

        if (string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(fileName))
            return;

        _watcher = new FileSystemWatcher(directory, fileName)
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size,
            EnableRaisingEvents = true
        };

        _watcher.Changed += OnFileChanged;
    }

    private void OnFileChanged(object sender, FileSystemEventArgs e)
    {
        if (e.ChangeType == WatcherChangeTypes.Changed)
            _onChanged(e.FullPath);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_watcher != null)
        {
            _watcher.EnableRaisingEvents = false;
            _watcher.Changed -= OnFileChanged;
            _watcher.Dispose();
            _watcher = null;
        }
    }
}
