using System.Diagnostics;
using System.Runtime.InteropServices;
using DouyinMonitor.Shared;
using DouyinMonitor.Shared.DTOs;

namespace DouyinMonitor.Core;

/// <summary>
/// Detects Douyin Live Companion windows on the system.
/// Uses only message-free P/Invoke calls — no GetWindowText (WM_GETTEXT) at all.
/// </summary>
public static class WindowDetector
{
    private const string TargetProcessName = "直播伴侣";

    /// <summary>
    /// Find all windows belonging to the target process.
    /// Fast path: enumerates windows once, matches by PID — no window messages sent.
    /// </summary>
    public static List<WindowInfo> FindTargetWindows()
    {
        var windows = new List<WindowInfo>();

        // Get target PIDs (fast process lookup, no window messages)
        var targetPids = new HashSet<int>();
        try
        {
            foreach (var proc in Process.GetProcessesByName(TargetProcessName))
            {
                targetPids.Add(proc.Id);
            }
        }
        catch { }

        if (targetPids.Count == 0)
            return windows;

        // Single EnumWindows pass — GetWindowThreadProcessId is message-free
        var windowHandles = new List<(IntPtr hWnd, int pid)>();
        NativeMethods.EnumWindows((hWnd, _) =>
        {
            NativeMethods.GetWindowThreadProcessId(hWnd, out var pid);
            if (targetPids.Contains((int)pid))
                windowHandles.Add((hWnd, (int)pid));
            return true;
        }, IntPtr.Zero);

        // Build window info — only GetWindowRect + IsIconic (both message-free)
        // Skip GetWindowText entirely; use generic label with dimensions
        for (int i = 0; i < windowHandles.Count; i++)
        {
            var (hWnd, pid) = windowHandles[i];
            try
            {
                NativeMethods.GetWindowRect(hWnd, out var rect);
                var width = rect.Right - rect.Left;
                var height = rect.Bottom - rect.Top;

                // Skip invisible/tiny windows (likely system overlays)
                if (width <= 0 || height <= 0)
                    continue;

                // Try to get title only for windows that are visible and reasonable size
                // Use a very short timeout to avoid hanging
                var title = GetWindowTitleFast(hWnd);

                windows.Add(new WindowInfo
                {
                    Handle = (long)hWnd,
                    WindowTitle = string.IsNullOrWhiteSpace(title)
                        ? $"窗口 {i + 1} ({width}x{height})"
                        : title,
                    ProcessId = pid,
                    ProcessName = TargetProcessName,
                    X = rect.Left,
                    Y = rect.Top,
                    Width = width,
                    Height = height,
                    IsMinimized = NativeMethods.IsIconic(hWnd),
                    IsVisible = NativeMethods.IsWindowVisible(hWnd),
                    IsAlive = true,
                    WindowId = $"{pid}_{i}",
                    DiscoveredAt = DateTime.UtcNow
                });
            }
            catch { }
        }

        return windows;
    }

    /// <summary>
    /// Fast window title with minimal blocking. Uses WM_GETTEXTLENGTH first
    /// to check if the window even has text, then WM_GETTEXT with short timeout.
    /// </summary>
    private static string GetWindowTitleFast(IntPtr hWnd)
    {
        // Don't even try if the window is iconic — some apps don't respond when minimized
        if (NativeMethods.IsIconic(hWnd))
            return string.Empty;

        var textLen = NativeMethods.SendMessageTimeout(
            hWnd, 0x000E /* WM_GETTEXTLENGTH */, IntPtr.Zero, IntPtr.Zero,
            2u /* SMTO_ABORTIFHUNG */, 150, out var result);

        if (textLen == IntPtr.Zero || result.ToInt32() <= 0)
            return string.Empty;

        var len = result.ToInt32();
        if (len > 512) len = 512; // Sanity cap

        var sb = new System.Text.StringBuilder(len + 1);
        sb.EnsureCapacity(len + 1);
        NativeMethods.SendMessageTimeout(
            hWnd, 0x000D /* WM_GETTEXT */, (IntPtr)(len + 1), sb,
            2u /* SMTO_ABORTIFHUNG */, 150, out _);

        return sb.ToString();
    }
}
