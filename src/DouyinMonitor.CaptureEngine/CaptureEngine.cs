using DouyinMonitor.ConfigService;
using DouyinMonitor.LogService;
using DouyinMonitor.Shared.DTOs;
using DouyinMonitor.Shared.Enums;

namespace DouyinMonitor.CaptureEngine;

/// <summary>
/// Orchestrates screenshot capture with automatic backend fallback chain.
/// </summary>
public class CaptureEngine : IDisposable
{
    private readonly List<ICaptureBackend> _backends = new();
    private readonly CapturePolicy _policy;
    private readonly ILogManager _log;
    private ICaptureBackend? _activeBackend;
    private IntPtr _targetWindow;
    private long _frameCount;
    private bool _disposed;

    public ICaptureBackend? ActiveBackend => _activeBackend;
    public CapturePolicy Policy => _policy;
    public long FrameCount => _frameCount;

    public CaptureEngine(AppConfig config, ILogManager log)
    {
        _log = log;
        _policy = new CapturePolicy(
            config.Capture.Frequency.NormalMs,
            config.Capture.Frequency.SuspiciousMs,
            config.Capture.Frequency.ConfirmedMs);

        // Register backends in priority order
        foreach (var backendName in config.Capture.FallbackOrder)
        {
            ICaptureBackend? backend = backendName.ToUpperInvariant() switch
            {
                "PRINTWINDOW" => new PrintWindowBackend(),
                "BITBLT" => new BitBltBackend(),
                // WGC and DXGI require additional Windows SDK packages - deferred to Phase 2
                _ => null
            };

            if (backend != null && backend.IsAvailable)
                _backends.Add(backend);
        }

        _log.Info("CaptureEngine", $"Initialized with {_backends.Count} backend(s): " +
            string.Join(", ", _backends.Select(b => b.Name)));
    }

    public bool Initialize(IntPtr hWnd)
    {
        _targetWindow = hWnd;

        foreach (var backend in _backends)
        {
            if (backend.Initialize(hWnd))
            {
                _activeBackend = backend;
                _log.Info("CaptureEngine", $"Active backend: {backend.Name}");
                return true;
            }

            _log.Warn("CaptureEngine", $"Backend {backend.Name} initialization failed, trying next",
                errorCode: "E_CAP_003");
        }

        _log.Error("CaptureEngine", "All capture backends failed to initialize",
            errorCode: "E_CAP_002");
        return false;
    }

    public CaptureFrame? Capture()
    {
        if (_disposed || _activeBackend == null)
            return null;

        CaptureFrame? frame = null;

        // Try active backend first
        try
        {
            frame = _activeBackend.Capture(_targetWindow);
        }
        catch (Exception ex)
        {
            _log.Warn("CaptureEngine", $"Backend {_activeBackend.Name} failed: {ex.Message}",
                errorCode: "E_CAP_003");
        }

        // Fallback: try other backends
        if (frame == null)
        {
            foreach (var backend in _backends.Where(b => b != _activeBackend))
            {
                try
                {
                    frame = backend.Capture(_targetWindow);
                    if (frame != null)
                    {
                        _log.Warn("CaptureEngine",
                            $"Fell back from {_activeBackend.Name} to {backend.Name}",
                            errorCode: "E_CAP_003");
                        _activeBackend = backend;
                        break;
                    }
                }
                catch { /* try next */ }
            }
        }

        if (frame == null)
        {
            _log.Error("CaptureEngine", "All capture backends failed", errorCode: "E_CAP_002");
            return null;
        }

        frame.FrameNumber = Interlocked.Increment(ref _frameCount);
        frame.WindowId = _targetWindow.ToString("X");

        return frame;
    }

    public void UpdatePolicy(AlertStatus status)
    {
        _policy.Update(status);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        foreach (var backend in _backends)
            backend.Dispose();
    }
}
