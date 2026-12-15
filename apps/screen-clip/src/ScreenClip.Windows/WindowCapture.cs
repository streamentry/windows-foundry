using System.Runtime.InteropServices;

namespace ScreenClip.Windows;

public sealed record WindowInfo(nint Handle, string Title, int ProcessId)
{
    /// <summary>The title alone: what list controls and screen readers show.</summary>
    public override string ToString() => Title;
}

/// <summary>
/// Lists the windows a user can pick for capture. Capture itself is <see cref="GraphicsCapture"/>: PrintWindow was
/// measured unreliable (white client area for hardware-rendered WPF, black regions after a DPI change).
/// </summary>
public static unsafe partial class WindowCapture
{
    /// <summary>Visible, titled, non-cloaked top-level windows, excluding tool windows and the calling process.</summary>
    public static IReadOnlyList<WindowInfo> List(bool includeOwnProcess = false)
    {
        var found = new List<WindowInfo>();
        var handle = GCHandle.Alloc(found);
        try { EnumWindows(&Collect, GCHandle.ToIntPtr(handle)); }
        finally { handle.Free(); }
        int self = Environment.ProcessId;
        return found.Where(w => includeOwnProcess || w.ProcessId != self).OrderBy(w => w.Title, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    [UnmanagedCallersOnly]
    private static int Collect(nint hwnd, nint state)
    {
        var list = (List<WindowInfo>)GCHandle.FromIntPtr(state).Target!;
        if (!IsWindowVisible(hwnd) || (GetWindowLongPtrW(hwnd, GwlExStyle) & WsExToolWindow) != 0) return 1;
        int cloaked = 0;
        if (DwmGetWindowAttribute(hwnd, DwmwaCloaked, &cloaked, sizeof(int)) == 0 && cloaked != 0) return 1;
        string title = Title(hwnd);
        if (title.Length == 0) return 1;
        GetWindowThreadProcessId(hwnd, out uint pid);
        list.Add(new(hwnd, title, (int)pid));
        return 1;
    }

    public static string Title(nint hwnd)
    {
        int length = GetWindowTextLengthW(hwnd);
        if (length <= 0) return "";
        var buffer = new char[Math.Min(length, 1024) + 1];
        fixed (char* p = buffer)
        {
            int copied = GetWindowTextW(hwnd, p, buffer.Length);
            return new string(buffer, 0, Math.Max(0, copied)).Trim();
        }
    }

    private const int GwlExStyle = -20;
    private const long WsExToolWindow = 0x80;
    private const uint DwmwaCloaked = 14;

    [LibraryImport("user32.dll")] private static partial int EnumWindows(delegate* unmanaged<nint, nint, int> callback, nint state);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool IsWindowVisible(nint hwnd);
    [LibraryImport("user32.dll")] private static partial long GetWindowLongPtrW(nint hwnd, int index);
    [LibraryImport("user32.dll")] private static partial int GetWindowTextLengthW(nint hwnd);
    [LibraryImport("user32.dll")] private static partial int GetWindowTextW(nint hwnd, char* text, int max);
    [LibraryImport("user32.dll")] private static partial uint GetWindowThreadProcessId(nint hwnd, out uint processId);
    [LibraryImport("dwmapi.dll")] private static partial int DwmGetWindowAttribute(nint hwnd, uint attribute, void* value, int size);
}
