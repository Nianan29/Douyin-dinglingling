using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using DouyinMonitor.Shared;
using DouyinMonitor.Shared.DTOs;

namespace DouyinMonitor.CaptureEngine;

/// <summary>
/// Fallback capture backend using GDI BitBlt / Graphics.CopyFromScreen.
/// Requires the window to be visible on screen (not minimized).
/// </summary>
public class BitBltBackend : ICaptureBackend
{
    public string Name => "BitBlt";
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
            graphics.CopyFromScreen(rect.Left, rect.Top, 0, 0, new Size(width, height));

            var frame = new CaptureFrame
            {
                Width = width,
                Height = height,
                Backend = Name,
                CapturedAt = DateTime.UtcNow
            };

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
