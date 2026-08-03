using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using DouyinMonitor.Shared;
using DouyinMonitor.Shared.DTOs;

namespace DouyinMonitor.CaptureEngine;

/// <summary>
/// Capture backend using PrintWindow API. Works with many windows including partially obscured ones.
/// </summary>
public class PrintWindowBackend : ICaptureBackend
{
    public string Name => "PrintWindow";
    public bool IsAvailable => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

    public bool Initialize(IntPtr hWnd)
    {
        return IsAvailable && hWnd != IntPtr.Zero;
    }

    public CaptureFrame? Capture(IntPtr hWnd)
    {
        try
        {
            if (!NativeMethods.GetWindowRect(hWnd, out var rect))
                return null;

            var width = rect.Right - rect.Left;
            var height = rect.Bottom - rect.Top;

            if (width <= 0 || height <= 0)
                return null;

            using var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using var graphics = Graphics.FromImage(bitmap);
            var hdc = graphics.GetHdc();

            // PrintWindow: PW_RENDERFULLCONTENT = 2 (Win 8.1+), PW_CLIENTONLY = 1
            var result = NativeMethods.PrintWindow(hWnd, hdc, 2);
            graphics.ReleaseHdc(hdc);

            if (!result)
            {
                // Retry with PW_CLIENTONLY
                hdc = graphics.GetHdc();
                result = NativeMethods.PrintWindow(hWnd, hdc, 1);
                graphics.ReleaseHdc(hdc);
            }

            if (!result)
            {
                // Fallback: copy from screen at window location
                graphics.CopyFromScreen(rect.Left, rect.Top, 0, 0, new Size(width, height));
            }

            var frame = new CaptureFrame
            {
                Width = width,
                Height = height,
                Backend = Name,
                CapturedAt = DateTime.UtcNow
            };

            // Extract pixel data
            var bmpData = bitmap.LockBits(
                new Rectangle(0, 0, width, height),
                ImageLockMode.ReadOnly,
                PixelFormat.Format32bppArgb);

            frame.Stride = bmpData.Stride;
            frame.PixelData = new byte[bmpData.Stride * height];
            Marshal.Copy(bmpData.Scan0, frame.PixelData, 0, frame.PixelData.Length);

            bitmap.UnlockBits(bmpData);

            return frame;
        }
        catch
        {
            return null;
        }
    }

    public void Dispose() { }
}
