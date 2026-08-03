using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using DouyinMonitor.ConfigService;
using DouyinMonitor.LogService;
using DouyinMonitor.Shared;
using DouyinMonitor.Shared.DTOs;
using DouyinMonitor.Shared.Interfaces;
using OpenCvSharp;
using SizeWin = System.Drawing.Size;

namespace DouyinMonitor.WeChatAutomation;

/// <summary>
/// Automates WeChat desktop client to initiate a voice/video call
/// when an alert is confirmed.
///
/// Sequence: Find WeChat → Activate → Ctrl+F → Paste contact → Enter →
///           Template-match phone icon → Click
/// </summary>
public class WeChatVoiceCallAction : IAutomationAction
{
    private readonly WeChatAutomationConfig _config;
    private readonly WeChatWindowFinder _finder;
    private readonly InputSimulator _input;
    private readonly ILogManager _log;
    private Mat? _phoneTemplate;
    private bool _templateLoaded;

    /// <summary>
    /// Serializes WeChat call sequences across alerts. Two alerts firing close
    /// together would otherwise interleave SendInput calls (Ctrl+F, paste,
    /// click) and produce garbled WeChat state. With cooldown the typical wait
    /// time is short; if a second alert is ready before the first finishes we
    /// just skip it rather than queue indefinitely.
    /// </summary>
    private static readonly SemaphoreSlim _executionGate = new(1, 1);

    public string Name => $"微信自动拨号 → {_config.ContactName}";
    public bool IsEnabled => _config.Enabled && !string.IsNullOrWhiteSpace(_config.ContactName);

    public WeChatVoiceCallAction(WeChatAutomationConfig config, ILogManager log)
    {
        _config = config;
        _log = log;
        _finder = new WeChatWindowFinder(config.WeChatWindowClassName, log);
        _input = new InputSimulator(config.KeyPressDelayMs, log);
    }

    /// <summary>
    /// Execute the full call sequence. Never throws.
    /// </summary>
    public Task<bool> ExecuteAsync(AlertEvent alertEvent, CancellationToken ct)
    {
        return Task.Run(() => ExecuteSync(ct), ct);
    }

    private bool ExecuteSync(CancellationToken ct)
    {
        // Try to acquire the global gate. If a previous WeChat sequence is still
        // running, skip this one rather than queue — the upstream cooldown will
        // already deduplicate genuine repeats, and queuing would let stale
        // alerts pile up keystrokes.
        if (!_executionGate.Wait(0, ct))
        {
            _log.Warn("WeChatCall",
                "Skipping call: another WeChat automation is already in progress.");
            return false;
        }

        try
        {
            if (ct.IsCancellationRequested) return false;

            // ---- Step 1: Find WeChat window ----
            _log.Info("WeChatCall", "Step 1: Finding WeChat window...");
            var result = _finder.FindWeChatWindow();
            if (result == null)
            {
                _log.Warn("WeChatCall", "WeChat not found — is it running?");
                return false;
            }
            var (hWnd, rect) = result.Value;

            // ---- Step 2: Activate WeChat ----
            _log.Info("WeChatCall", $"Step 2: Activating WeChat (0x{hWnd:X})...");
            if (NativeMethods.IsIconic(hWnd))
            {
                NativeMethods.ShowWindow(hWnd, NativeMethods.SW_RESTORE);
                _input.Wait(_config.ActivateDelayMs);
            }
            NativeMethods.SetForegroundWindow(hWnd);
            _input.Wait(_config.ActivateDelayMs);

            // Verify activation
            var fg = NativeMethods.GetForegroundWindow();
            if (fg != hWnd)
            {
                _log.Warn("WeChatCall",
                    $"SetForegroundWindow may have failed: fg=0x{fg:X}. Continuing anyway...");
            }

            // ---- Step 3: Open search (Ctrl+F) ----
            _log.Info("WeChatCall", "Step 3: Opening search (Ctrl+F)...");
            _input.SendKeyCombo(NativeMethods.VK_CONTROL, (byte)'F');
            _input.Wait(_config.KeyPressDelayMs * 2);

            // ---- Step 4: Type contact name via clipboard ----
            _log.Info("WeChatCall", $"Step 4: Typing contact '{_config.ContactName}'...");
            _input.TypeText(_config.ContactName);
            _input.Wait(_config.KeyPressDelayMs * 3);

            // ---- Step 5: Press Enter to open chat ----
            _log.Info("WeChatCall", "Step 5: Opening chat (Enter)...");
            _input.PressEnter();
            _input.Wait(_config.ActivateDelayMs * 2);

            // ---- Step 6: Find and click voice call button ----
            _log.Info("WeChatCall", "Step 6: Finding voice call button...");

            bool clicked = TryClickViaTemplateMatch(hWnd);
            if (!clicked)
            {
                _log.Info("WeChatCall", "Template match failed, trying UIAutomation...");
                clicked = TryClickViaUIAutomation(hWnd);
            }
            // No coordinate-grid fallback: blind-clicking 16 spots on the WeChat
            // toolbar can hit destructive buttons (delete contact, report, etc).
            // If both template and UIA fail, the user must add/improve the
            // 'wechat_phone.png' template or update the WeChat client.

            if (!clicked)
            {
                _log.Warn("WeChatCall",
                    $"Call NOT initiated for {_config.ContactName}: " +
                    "both template-match and UIAutomation failed. " +
                    "Please update 'templates/wechat_phone.png' to match your WeChat version.");
            }
            else
            {
                _log.Info("WeChatCall", $"Call initiated successfully to {_config.ContactName}");
            }

            return clicked;
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex)
        {
            _log.Error("WeChatCall", $"Exception: {ex.Message}", exception: ex);
            return false;
        }
        finally
        {
            _executionGate.Release();
        }
    }

    // ---- Template Matching (primary) ----

    private bool TryClickViaTemplateMatch(IntPtr hWnd)
    {
        try
        {
            // Load phone icon template (lazy, once)
            if (!_templateLoaded)
            {
                _templateLoaded = true;
                var templatePath = FindPhoneTemplate();
                if (templatePath == null)
                {
                    _log.Warn("WeChatCall",
                        "Phone icon template not found. " +
                        "Save a screenshot of the WeChat voice call button as 'templates/wechat_phone.png'");
                    return false;
                }
                _phoneTemplate = Cv2.ImRead(templatePath, ImreadModes.Grayscale);
                if (_phoneTemplate.Empty())
                {
                    _log.Warn("WeChatCall", $"Failed to load template: {templatePath}");
                    return false;
                }
                _log.Info("WeChatCall",
                    $"Loaded phone template: {templatePath} ({_phoneTemplate.Width}x{_phoneTemplate.Height})");
            }

            if (_phoneTemplate == null || _phoneTemplate.Empty()) return false;

            // Capture WeChat window area from screen
            NativeMethods.GetWindowRect(hWnd, out var rect);
            int w = rect.Right - rect.Left;
            int h = rect.Bottom - rect.Top;

            using var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.CopyFromScreen(rect.Left, rect.Top, 0, 0, new SizeWin(w, h));
            }

            // Convert Bitmap to OpenCV Mat (avoid OpenCvSharp.Extensions, use Marshal.Copy)
            var bmpData = bmp.LockBits(
                new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            Mat scene;
            try
            {
                scene = new Mat(h, w, MatType.CV_8UC3);
                // Copy row by row (Bitmap stride may have padding)
                var rowBytes = w * 3;
                var buf = new byte[rowBytes];
                for (int y = 0; y < h; y++)
                {
                    Marshal.Copy(bmpData.Scan0 + y * bmpData.Stride, buf, 0, rowBytes);
                    Marshal.Copy(buf, 0, scene.Data + y * rowBytes, rowBytes);
                }
            }
            finally
            {
                bmp.UnlockBits(bmpData);
            }

            // Convert to grayscale and match template
            using var sceneGray = new Mat();
            Cv2.CvtColor(scene, sceneGray, ColorConversionCodes.BGR2GRAY);
            scene.Dispose();

            using var result = new Mat();
            Cv2.MatchTemplate(sceneGray, _phoneTemplate, result, TemplateMatchModes.CCoeffNormed);

            Cv2.MinMaxLoc(result, out _, out double maxVal, out _, out OpenCvSharp.Point maxLoc);

            _log.Info("WeChatCall",
                $"Template match: confidence={maxVal:F3}, at=({maxLoc.X},{maxLoc.Y}), " +
                $"window=({rect.Left},{rect.Top}) size={w}x{h}");

            if (maxVal < 0.70)
            {
                _log.Warn("WeChatCall",
                    $"Template match confidence too low: {maxVal:F3} < 0.70");
                return false;
            }

            // Click at center of match
            int clickX = rect.Left + maxLoc.X + _phoneTemplate.Width / 2;
            int clickY = rect.Top + maxLoc.Y + _phoneTemplate.Height / 2;
            _log.Info("WeChatCall", $"Template match hit! Clicking at ({clickX},{clickY})");
            _input.ClickAt(clickX, clickY);

            return true;
        }
        catch (Exception ex)
        {
            _log.Warn("WeChatCall", $"Template match failed: {ex.Message}");
            return false;
        }
    }

    private static string? FindPhoneTemplate()
    {
        // Search for wechat_phone.png in all template directories
        var candidates = new List<string>();

        var baseDir = AppDomain.CurrentDomain.BaseDirectory;
        var dir = new DirectoryInfo(baseDir);
        for (int i = 0; i < 10 && dir != null; i++)
        {
            candidates.Add(Path.Combine(dir.FullName, "templates", "wechat_phone.png"));
            candidates.Add(Path.Combine(dir.FullName, "templates", "wechat_phone.jpg"));
            dir = dir.Parent;
        }

        return candidates.FirstOrDefault(File.Exists);
    }

    // ---- UIAutomation (secondary) ----

    private bool TryClickViaUIAutomation(IntPtr hWnd)
    {
        try
        {
            var element = System.Windows.Automation.AutomationElement.FromHandle(hWnd);
            if (element == null) return false;

            var buttonName = _config.CallType == "video" ? "视频通话" : "语音通话";
            var condition = new System.Windows.Automation.PropertyCondition(
                System.Windows.Automation.AutomationElement.NameProperty, buttonName,
                System.Windows.Automation.PropertyConditionFlags.IgnoreCase);

            var button = element.FindFirst(
                System.Windows.Automation.TreeScope.Descendants, condition);

            if (button == null) return false;

            if (button.TryGetCurrentPattern(
                System.Windows.Automation.InvokePattern.Pattern, out object pattern))
            {
                ((System.Windows.Automation.InvokePattern)pattern).Invoke();
                _log.Info("WeChatCall", $"UIA: Clicked '{buttonName}' via InvokePattern");
                return true;
            }
            return false;
        }
        catch (Exception ex)
        {
            _log.Warn("WeChatCall", $"UIAutomation failed: {ex.Message}");
            return false;
        }
    }
}
