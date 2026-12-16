using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ScreenClip.App;

/// <summary>A window the user can choose to capture.</summary>
public sealed record CaptureTarget(nint Handle, string Title, string Process)
{
    public override string ToString() => $"{Title}  ({Process})";
}

/// <summary>
/// Captures one window the user picked, once, when they ask. Uses PrintWindow with PW_RENDERFULLCONTENT so the
/// window's own pixels are captured even when other windows overlap it. Nothing runs in the background.
/// </summary>
internal static partial class WindowCapture
{
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public uint Size; public int Width, Height; public ushort Planes, BitCount; public uint Compression, SizeImage;
        public int XPelsPerMeter, YPelsPerMeter; public uint ClrUsed, ClrImportant;
    }

    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool IsWindowVisible(nint hwnd);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool IsIconic(nint hwnd);
    [LibraryImport("dwmapi.dll")] private static partial int DwmGetWindowAttribute(nint hwnd, uint attribute, out Rect value, uint size);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetWindowRect(nint hwnd, out Rect rect);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool PrintWindow(nint hwnd, nint hdc, uint flags);
    [LibraryImport("user32.dll")] private static partial nint GetDC(nint hwnd);
    [LibraryImport("user32.dll")] private static partial int ReleaseDC(nint hwnd, nint hdc);
    [LibraryImport("gdi32.dll")] private static partial nint CreateCompatibleDC(nint hdc);
    [LibraryImport("gdi32.dll")] private static partial nint CreateCompatibleBitmap(nint hdc, int width, int height);
    [LibraryImport("gdi32.dll")] private static partial nint SelectObject(nint hdc, nint obj);
    [LibraryImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool DeleteObject(nint obj);
    [LibraryImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool DeleteDC(nint hdc);
    [LibraryImport("user32.dll")] private static partial nint SetThreadDpiAwarenessContext(nint context);
    [LibraryImport("gdi32.dll")] private static partial int GetDIBits(nint hdc, nint bitmap, uint start, uint lines, byte[] bits, ref BitmapInfoHeader info, uint usage);

    private const uint PrintRenderFullContent = 2;
    private const uint ExtendedFrameBounds = 9;
    public const int MaxSide = 8000;

    /// <summary>Visible, non-minimized main windows with a title, excluding this app.</summary>
    public static IReadOnlyList<CaptureTarget> List()
    {
        int self = Environment.ProcessId;
        var targets = new List<CaptureTarget>();
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                try
                {
                    nint h = p.MainWindowHandle;
                    if (h == 0 || p.Id == self || !IsWindowVisible(h) || IsIconic(h) || string.IsNullOrWhiteSpace(p.MainWindowTitle)) continue;
                    targets.Add(new(h, p.MainWindowTitle.Length > 80 ? p.MainWindowTitle[..80] + "…" : p.MainWindowTitle, p.ProcessName));
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            }
        }
        return targets.OrderBy(t => t.Title, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    /// <summary>Captures the window's visible frame as top-down BGRA8 pixels, at its real pixel size.</summary>
    public static (byte[] Pixels, int Width, int Height) Capture(nint hwnd)
    {
        // Without per-monitor DPI awareness Windows reports scaled-down sizes and the capture is shrunk.
        nint previousContext = SetThreadDpiAwarenessContext(-4); // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2
        try { return CaptureAware(hwnd); }
        finally { if (previousContext != 0) SetThreadDpiAwarenessContext(previousContext); }
    }

    private static (byte[] Pixels, int Width, int Height) CaptureAware(nint hwnd)
    {
        if (!IsWindowVisible(hwnd) || IsIconic(hwnd)) throw new InvalidOperationException("That window is closed or minimized.");
        if (!GetWindowRect(hwnd, out var window)) throw new InvalidOperationException("That window is no longer available.");
        // The visible frame excludes the invisible resize border that GetWindowRect includes on Windows 10 and 11.
        var frame = DwmGetWindowAttribute(hwnd, ExtendedFrameBounds, out var f, (uint)Marshal.SizeOf<Rect>()) == 0 ? f : window;
        int fullWidth = window.Right - window.Left, fullHeight = window.Bottom - window.Top;
        if (fullWidth <= 0 || fullHeight <= 0 || fullWidth > MaxSide || fullHeight > MaxSide) throw new InvalidOperationException("That window's size is not supported.");
        nint screen = GetDC(0), memory = 0, bitmap = 0, previous = 0;
        try
        {
            memory = CreateCompatibleDC(screen);
            bitmap = CreateCompatibleBitmap(screen, fullWidth, fullHeight);
            if (memory == 0 || bitmap == 0) throw new InvalidOperationException("Not enough memory to capture that window.");
            previous = SelectObject(memory, bitmap);
            if (!PrintWindow(hwnd, memory, PrintRenderFullContent)) throw new InvalidOperationException("Windows did not let this window be captured.");
            SelectObject(memory, previous); previous = 0;
            var header = new BitmapInfoHeader { Size = (uint)Marshal.SizeOf<BitmapInfoHeader>(), Width = fullWidth, Height = -fullHeight, Planes = 1, BitCount = 32 };
            byte[] full = new byte[fullWidth * fullHeight * 4];
            if (GetDIBits(memory, bitmap, 0, (uint)fullHeight, full, ref header, 0) != fullHeight) throw new InvalidOperationException("Could not read the captured pixels.");
            // Crop to the visible frame and make every pixel opaque (GDI leaves alpha undefined).
            int left = Math.Clamp(frame.Left - window.Left, 0, fullWidth - 1), top = Math.Clamp(frame.Top - window.Top, 0, fullHeight - 1);
            int width = Math.Clamp(frame.Right - frame.Left, 1, fullWidth - left), height = Math.Clamp(frame.Bottom - frame.Top, 1, fullHeight - top);
            byte[] pixels = new byte[width * height * 4];
            for (int y = 0; y < height; y++)
                Buffer.BlockCopy(full, ((top + y) * fullWidth + left) * 4, pixels, y * width * 4, width * 4);
            for (int i = 3; i < pixels.Length; i += 4) pixels[i] = 255;
            return (pixels, width, height);
        }
        finally
        {
            if (previous != 0) SelectObject(memory, previous);
            if (bitmap != 0) DeleteObject(bitmap);
            if (memory != 0) DeleteDC(memory);
            ReleaseDC(0, screen);
        }
    }
}
