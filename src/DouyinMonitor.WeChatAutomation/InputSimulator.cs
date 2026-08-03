using System.Runtime.InteropServices;
using DouyinMonitor.LogService;
using DouyinMonitor.Shared;

namespace DouyinMonitor.WeChatAutomation;

/// <summary>
/// Low-level keyboard and mouse input simulation via SendInput + legacy fallbacks.
/// </summary>
public class InputSimulator
{
    private readonly ILogManager? _log;
    private readonly int _defaultDelayMs;

    public InputSimulator(int defaultDelayMs = 50, ILogManager? log = null)
    {
        _defaultDelayMs = defaultDelayMs;
        _log = log;
    }

    // ---- Keyboard ----

    /// <summary>Send a single virtual key down/up pair with delay between.</summary>
    public void SendKey(byte vk, bool keyDown, int? delayMs = null)
    {
        var input = new NativeMethods.INPUT
        {
            type = NativeMethods.INPUT_KEYBOARD,
            U = new NativeMethods.INPUTUNION
            {
                ki = new NativeMethods.KEYBDINPUT
                {
                    wVk = vk,
                    wScan = 0,
                    dwFlags = keyDown ? 0 : NativeMethods.KEYEVENTF_KEYUP,
                    time = 0,
                    dwExtraInfo = UIntPtr.Zero
                }
            }
        };
        NativeMethods.SendInput(1, new[] { input }, Marshal.SizeOf<NativeMethods.INPUT>());
        if (delayMs != null)
            Thread.Sleep(delayMs.Value);
    }

    /// <summary>Press and release a key.</summary>
    public void PressKey(byte vk)
    {
        SendKey(vk, true);
        Thread.Sleep(_defaultDelayMs);
        SendKey(vk, false);
    }

    /// <summary>Send a key combo: modifier down, key down, key up, modifier up.</summary>
    public void SendKeyCombo(byte modifier, byte key)
    {
        SendKey(modifier, true, 0);
        Thread.Sleep(_defaultDelayMs);
        SendKey(key, true, 0);
        Thread.Sleep(_defaultDelayMs);
        SendKey(key, false, 0);
        Thread.Sleep(_defaultDelayMs);
        SendKey(modifier, false, 0);
    }

    /// <summary>Type text using clipboard paste (handles Chinese characters).</summary>
    public void TypeText(string text)
    {
        if (string.IsNullOrEmpty(text)) return;

        // Use clipboard to support non-ASCII characters (Chinese IME bypass)
        // Must run on STA thread
        bool needsSta = Thread.CurrentThread.GetApartmentState() != ApartmentState.STA;
        if (needsSta)
        {
            var t = new Thread(() => ClipboardPaste(text));
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
        }
        else
        {
            ClipboardPaste(text);
        }
    }

    private void ClipboardPaste(string text)
    {
        // Save the user's existing clipboard content so we can restore it after
        // pasting. WeChat automation should not silently destroy whatever the
        // user had copied.
        System.Windows.Forms.IDataObject? previousData = null;
        try
        {
            try { previousData = System.Windows.Forms.Clipboard.GetDataObject(); }
            catch { previousData = null; }

            System.Windows.Forms.Clipboard.SetText(text);
            // Ctrl+V to paste
            Thread.Sleep(50);
            SendKey(NativeMethods.VK_CONTROL, true, 0);
            Thread.Sleep(30);
            SendKey((byte)'V', true, 0);
            Thread.Sleep(30);
            SendKey((byte)'V', false, 0);
            Thread.Sleep(30);
            SendKey(NativeMethods.VK_CONTROL, false, 0);

            // Give the target app a moment to consume the paste before we
            // restore — otherwise we may overwrite the clipboard before the
            // target reads it.
            Thread.Sleep(100);
        }
        catch (Exception ex)
        {
            _log?.Warn("InputSimulator", $"ClipboardPaste failed: {ex.Message}");
        }
        finally
        {
            if (previousData is not null)
            {
                try
                {
                    System.Windows.Forms.Clipboard.SetDataObject(previousData, copy: true);
                }
                catch
                {
                    // Restoration is best-effort — some data formats can't be
                    // round-tripped (e.g. images from certain apps). Ignore.
                }
            }
        }
    }

    public void PressEnter() => PressKey(NativeMethods.VK_RETURN);
    public void PressEscape() => PressKey(NativeMethods.VK_ESCAPE);

    public void PressTab(int count = 1)
    {
        for (int i = 0; i < count; i++)
        {
            PressKey(NativeMethods.VK_TAB);
            Thread.Sleep(_defaultDelayMs);
        }
    }

    // ---- Mouse ----

    /// <summary>Click at screen coordinates (physical pixels).</summary>
    public void ClickAt(int screenX, int screenY)
    {
        NativeMethods.SetCursorPos(screenX, screenY);
        Thread.Sleep(30);

        NativeMethods.mouse_event(
            NativeMethods.MOUSEEVENTF_LEFTDOWN, 0, 0, 0, UIntPtr.Zero);
        Thread.Sleep(30);
        NativeMethods.mouse_event(
            NativeMethods.MOUSEEVENTF_LEFTUP, 0, 0, 0, UIntPtr.Zero);
    }

    /// <summary>Wait for a specified duration.</summary>
    public void Wait(int ms) => Thread.Sleep(ms);
}
