using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Xaml;

namespace Foundry;

/// <summary>
/// Sets the window icons from Assets/AppIcon.ico. Compiled into every app by Directory.Build.targets.
/// AppWindow.SetIcon(path) always loads one 32 px image, which skips the simplified 16-24 px drawing and
/// blurs the taskbar above 100% scaling, so the exact frames are loaded here instead.
/// </summary>
internal static class AppIcon
{
    private const int LargeIconMetric = 11;
    private const int SmallIconMetric = 49;
    private const uint ImageIcon = 1;
    private const uint LoadFromFile = 0x10;

    public static void Apply(Window window)
    {
        string path = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
        if (!System.IO.File.Exists(path))
            return;

        uint dpi = GetDpiForWindow(Win32Interop.GetWindowFromWindowId(window.AppWindow.Id));
        // The window uses these handles until the process exits, so they are not destroyed.
        nint small = Load(path, SmallIconMetric, dpi);
        nint large = Load(path, LargeIconMetric, dpi);
        if (small != 0)
            window.AppWindow.SetTitleBarIcon(Win32Interop.GetIconIdFromIcon(small));
        if (large != 0)
            window.AppWindow.SetTaskbarIcon(Win32Interop.GetIconIdFromIcon(large));
    }

    private static nint Load(string path, int metric, uint dpi)
    {
        int size = GetSystemMetricsForDpi(metric, dpi);
        return LoadImageW(0, path, ImageIcon, size, size, LoadFromFile);
    }

    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern nint LoadImageW(nint instance, string name, uint type, int width, int height, uint flags);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern uint GetDpiForWindow(nint window);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern int GetSystemMetricsForDpi(int index, uint dpi);
}
