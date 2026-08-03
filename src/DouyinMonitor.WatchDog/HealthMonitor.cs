using System.Diagnostics;
using DouyinMonitor.Shared;

namespace DouyinMonitor.WatchDog;

/// <summary>
/// Collects system resource metrics: CPU, memory, GDI objects, and thread count.
/// </summary>
public class HealthMonitor
{
    private readonly Process _process;
    private DateTime _lastCpuCheck = DateTime.UtcNow;
    private TimeSpan _lastCpuTime;

    public HealthMonitor()
    {
        _process = Process.GetCurrentProcess();
        _lastCpuTime = _process.TotalProcessorTime;
    }

    public double GetCpuUsagePercent()
    {
        var now = DateTime.UtcNow;
        var currentCpuTime = _process.TotalProcessorTime;

        var elapsedMs = (now - _lastCpuCheck).TotalMilliseconds;
        var cpuUsedMs = (currentCpuTime - _lastCpuTime).TotalMilliseconds;

        _lastCpuCheck = now;
        _lastCpuTime = currentCpuTime;

        if (elapsedMs <= 0) return 0;

        // CPU usage as percentage of total available CPU (all cores)
        var cpuPercent = (cpuUsedMs / (elapsedMs * Environment.ProcessorCount)) * 100;
        return Math.Round(cpuPercent, 1);
    }

    public long GetMemoryUsageMB()
    {
        _process.Refresh();
        return _process.WorkingSet64 / (1024 * 1024);
    }

    public int GetGdiObjectCount()
    {
        try
        {
            // Use the actual GDI object count via GetGuiResources, not HandleCount
            var count = NativeMethods.GetGuiResources(_process.Handle, 0); // GR_GDIOBJECTS = 0
            return count >= 0 ? count : -1;
        }
        catch
        {
            return -1; // Not available
        }
    }

    public int GetThreadCount()
    {
        _process.Refresh();
        return _process.Threads.Count;
    }

}
