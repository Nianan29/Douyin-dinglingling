using System.Diagnostics;
using DouyinMonitor.LogService;
using DouyinMonitor.Shared;

namespace DouyinMonitor.WeChatAutomation;

/// <summary>
/// Locates the WeChat (微信) desktop client main window.
/// Supports both Chinese (Weixin/Qt) and English (WeChat) versions.
/// </summary>
public class WeChatWindowFinder
{
    private readonly string _weChatClassName;
    private readonly ILogManager? _log;

    /// <summary>Process names to try, in priority order.</summary>
    private static readonly string[] ProcessNames = { "Weixin", "WeChat" };

    /// <summary>Class names to try, in priority order.</summary>
    private static readonly string[] ClassNames = {
        "Qt51514QWindowIcon",   // WeChat 3.x (Chinese) — Qt5-based
        "WeChatMainWndForPC",   // WeChat 3.x (English/International)
    };

    /// <summary>Windows smaller than this are ignored as popups/search panels.</summary>
    private const int MinWidth = 400;
    private const int MinHeight = 300;

    public WeChatWindowFinder(string weChatClassName = "Qt51514QWindowIcon", ILogManager? log = null)
    {
        _weChatClassName = weChatClassName;
        _log = log;
    }

    /// <summary>
    /// Find the WeChat MAIN window (largest visible).
    /// Returns (hWnd, rect) or null if WeChat is not running.
    /// </summary>
    public (IntPtr hWnd, NativeMethods.RECT rect)? FindWeChatWindow()
    {
        var candidates = new List<(IntPtr hWnd, NativeMethods.RECT rect, int area)>();

        // ---- Collect candidates from all strategies ----

        // Strategy 1: Configured class name
        if (!string.IsNullOrEmpty(_weChatClassName))
        {
            var hWnd = NativeMethods.FindWindow(_weChatClassName, null);
            if (hWnd != IntPtr.Zero && IsGoodCandidate(hWnd, out var r))
                candidates.Add((hWnd, r, (r.Right - r.Left) * (r.Bottom - r.Top)));
        }

        // Strategy 2: Known class names
        foreach (var cls in ClassNames)
        {
            if (cls == _weChatClassName) continue;
            var hWnd = NativeMethods.FindWindow(cls, null);
            if (hWnd != IntPtr.Zero && IsGoodCandidate(hWnd, out var r))
                candidates.Add((hWnd, r, (r.Right - r.Left) * (r.Bottom - r.Top)));
        }

        // Strategy 3: Title "微信"
        var titleHwnd = NativeMethods.FindWindow(null, "微信");
        if (titleHwnd != IntPtr.Zero && IsGoodCandidate(titleHwnd, out var tr))
            candidates.Add((titleHwnd, tr, (tr.Right - tr.Left) * (tr.Bottom - tr.Top)));

        // Strategy 4: Process enumeration — collect ALL visible windows
        var pids = new HashSet<int>();
        foreach (var name in ProcessNames)
        {
            try
            {
                var procs = Process.GetProcessesByName(name);
                foreach (var p in procs)
                {
                    pids.Add(p.Id);
                    p.Dispose();
                }
            }
            catch { }
        }

        if (pids.Count > 0)
        {
            NativeMethods.EnumWindows((hWnd, _) =>
            {
                NativeMethods.GetWindowThreadProcessId(hWnd, out uint pid);
                if (pids.Contains((int)pid) && NativeMethods.IsWindowVisible(hWnd))
                {
                    if (IsGoodCandidate(hWnd, out var r))
                        candidates.Add((hWnd, r, (r.Right - r.Left) * (r.Bottom - r.Top)));
                }
                return true;
            }, IntPtr.Zero);
        }

        // ---- Pick the largest candidate ----
        if (candidates.Count > 0)
        {
            var best = candidates.OrderByDescending(c => c.Item3).First();
            _log?.Info("WeChatWindowFinder",
                $"Found WeChat main window: hWnd=0x{best.hWnd:X}, " +
                $"size={best.rect.Right - best.rect.Left}x{best.rect.Bottom - best.rect.Top}, " +
                $"area={best.area}px (from {candidates.Count} candidates)");
            return (best.hWnd, best.rect);
        }

        // ---- Strategy 5: accept ANY visible WeChat window (even small) as last resort ----
        if (pids.Count > 0)
        {
            IntPtr anyFound = IntPtr.Zero;
            NativeMethods.EnumWindows((hWnd, _) =>
            {
                NativeMethods.GetWindowThreadProcessId(hWnd, out uint pid);
                if (pids.Contains((int)pid) && NativeMethods.IsWindowVisible(hWnd))
                {
                    anyFound = hWnd;
                    return false;
                }
                return true;
            }, IntPtr.Zero);

            if (anyFound != IntPtr.Zero)
            {
                NativeMethods.GetWindowRect(anyFound, out var rect);
                _log?.Warn("WeChatWindowFinder",
                    $"Fallback: accepting small window hWnd=0x{anyFound:X}, " +
                    $"size={rect.Right - rect.Left}x{rect.Bottom - rect.Top}");
                return (anyFound, rect);
            }
        }

        _log?.Warn("WeChatWindowFinder",
            $"WeChat not found (tried: {string.Join(", ", ProcessNames)})");
        return null;
    }

    private static bool IsGoodCandidate(IntPtr hWnd, out NativeMethods.RECT rect)
    {
        NativeMethods.GetWindowRect(hWnd, out rect);
        return (rect.Right - rect.Left) >= MinWidth &&
               (rect.Bottom - rect.Top) >= MinHeight;
    }
}
