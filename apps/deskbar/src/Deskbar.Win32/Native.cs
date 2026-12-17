using System.Runtime.InteropServices;

namespace Deskbar.Win32;

/// <summary>The Windows API surface used by the Win32 window. Blittable signatures only (Native AOT).</summary>
internal static unsafe partial class Native
{
    public const uint WM_DESTROY = 0x0002, WM_SIZE = 0x0005, WM_PAINT = 0x000F, WM_CLOSE = 0x0010, WM_ERASEBKGND = 0x0014,
        WM_SYSCOLORCHANGE = 0x0015, WM_SETTINGCHANGE = 0x001A, WM_SHOWWINDOW = 0x0018, WM_SETFONT = 0x0030, WM_GETMINMAXINFO = 0x0024,
        WM_COMMAND = 0x0111, WM_TIMER = 0x0113, WM_CTLCOLORBTN = 0x0135, WM_CTLCOLORSTATIC = 0x0138, WM_POWERBROADCAST = 0x0218,
        WM_DPICHANGED = 0x02E0, WM_THEMECHANGED = 0x031A, WM_APP = 0x8000;
    public const uint PBT_APMPOWERSTATUSCHANGE = 0x000A, PBT_POWERSETTINGCHANGE = 0x8013;
    public const uint WS_OVERLAPPEDWINDOW = 0x00CF0000, WS_CHILD = 0x40000000, WS_VISIBLE = 0x10000000, WS_TABSTOP = 0x00010000,
        WS_CLIPCHILDREN = 0x02000000, WS_EX_CONTROLPARENT = 0x00010000, SS_LEFT = 0x0, SS_NOPREFIX = 0x80, BS_DEFPUSHBUTTON = 0x1;
    public const int SW_SHOWNORMAL = 1, SIZE_MINIMIZED = 1, CW_USEDEFAULT = unchecked((int)0x80000000);
    public const uint DT_WORDBREAK = 0x10, DT_CALCRECT = 0x400, DT_NOPREFIX = 0x800, DT_SINGLELINE = 0x20;
    public const uint SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10;

    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct Msg { public nint Hwnd; public uint Message; public nint WParam, LParam; public uint Time; public Point Pt; public uint Private; }
    [StructLayout(LayoutKind.Sequential)] public struct MinMaxInfo { public Point Reserved, MaxSize, MaxPosition, MinTrackSize, MaxTrackSize; }
    [StructLayout(LayoutKind.Sequential)]
    public struct PaintStruct { public nint Hdc; public int Erase; public Rect Paint; public int Restore, IncUpdate; public fixed byte Reserved[32]; }
    [StructLayout(LayoutKind.Sequential)]
    public struct WndClassEx
    {
        public uint Size, Style; public delegate* unmanaged<nint, uint, nint, nint, nint> WndProc; public int ClsExtra, WndExtra;
        public nint Instance, Icon, Cursor, Background; public char* MenuName; public char* ClassName; public nint IconSmall;
    }
    [StructLayout(LayoutKind.Sequential)] public struct HighContrast { public uint Size, Flags; public nint DefaultScheme; }
    [StructLayout(LayoutKind.Sequential)] public struct PowerBroadcastSetting { public Guid PowerSetting; public uint DataLength; public uint Data; }
    [StructLayout(LayoutKind.Sequential)] public struct FileTime { public uint Low, High; public readonly ulong Value => ((ulong)High << 32) | Low; }
    [StructLayout(LayoutKind.Sequential)] public struct PowerStatus { public byte AC, Flag, Percent, SystemStatusFlag; public uint Life, FullLife; }
    [StructLayout(LayoutKind.Sequential)]
    public struct MemoryStatus { public uint Length, Load; public ulong TotalPhysical, AvailablePhysical, TotalPage, AvailablePage, TotalVirtual, AvailableVirtual, AvailableExtendedVirtual; }
    /// <summary>NL_NETWORK_CONNECTIVITY_HINT: level 0 unknown, 1 none, 2 local access, 3 internet, 4 constrained internet, 5 hidden.</summary>
    [StructLayout(LayoutKind.Sequential)] public struct ConnectivityHint { public int Level, Cost; public byte ApproachingDataLimit, OverDataLimit, Roaming; }

    /// <summary>GUID_POWER_SAVING_STATUS: battery saver (energy saver) on or off.</summary>
    public static readonly Guid PowerSavingStatus = new("E00958C0-C213-4ACE-AC77-FECCED2EEEA5");

    [LibraryImport("user32.dll")] public static partial ushort RegisterClassExW(in WndClassEx cls);
    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint CreateWindowExW(uint exStyle, string className, string? name, uint style, int x, int y, int w, int h, nint parent, nint menu, nint instance, nint param);
    [LibraryImport("user32.dll")] public static partial nint DefWindowProcW(nint hwnd, uint msg, nint w, nint l);
    [LibraryImport("user32.dll")] public static partial int GetMessageW(out Msg msg, nint hwnd, uint min, uint max);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] public static partial bool IsDialogMessageW(nint dialog, in Msg msg);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] public static partial bool TranslateMessage(in Msg msg);
    [LibraryImport("user32.dll")] public static partial nint DispatchMessageW(in Msg msg);
    [LibraryImport("user32.dll")] public static partial void PostQuitMessage(int code);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] public static partial bool ShowWindow(nint hwnd, int cmd);
    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)][return: MarshalAs(UnmanagedType.Bool)] public static partial bool SetWindowTextW(nint hwnd, string text);
    [LibraryImport("user32.dll")] public static partial nint SendMessageW(nint hwnd, uint msg, nint w, nint l);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] public static partial bool PostMessageW(nint hwnd, uint msg, nint w, nint l);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] public static partial bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, uint flags);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] public static partial bool GetClientRect(nint hwnd, out Rect rect);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] public static partial bool InvalidateRect(nint hwnd, nint rect, [MarshalAs(UnmanagedType.Bool)] bool erase);
    [LibraryImport("user32.dll")] public static partial nint BeginPaint(nint hwnd, out PaintStruct ps);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] public static partial bool EndPaint(nint hwnd, in PaintStruct ps);
    [LibraryImport("user32.dll")] public static partial int FillRect(nint hdc, in Rect rect, nint brush);
    [LibraryImport("user32.dll")] public static partial nuint SetTimer(nint hwnd, nuint id, uint ms, nint proc);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] public static partial bool KillTimer(nint hwnd, nuint id);
    [LibraryImport("user32.dll")] public static partial uint GetDpiForWindow(nint hwnd);
    [LibraryImport("user32.dll")] public static partial nint LoadCursorW(nint instance, nint name);
    [LibraryImport("user32.dll")] public static partial nint SetFocus(nint hwnd);
    [LibraryImport("user32.dll")] public static partial uint GetSysColor(int index);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] public static partial bool SystemParametersInfoW(uint action, uint param, ref HighContrast value, uint winIni);
    [LibraryImport("user32.dll")] public static partial nint RegisterPowerSettingNotification(nint recipient, in Guid setting, uint flags);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] public static partial bool UnregisterPowerSettingNotification(nint handle);
    [LibraryImport("user32.dll")] public static partial nint GetDC(nint hwnd);
    [LibraryImport("user32.dll")] public static partial int ReleaseDC(nint hwnd, nint hdc);
    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)] public static partial int DrawTextW(nint hdc, string text, int count, ref Rect rect, uint format);

    [LibraryImport("gdi32.dll", StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint CreateFontW(int height, int width, int escapement, int orientation, int weight, uint italic, uint underline, uint strike, uint charset, uint outPrecision, uint clipPrecision, uint quality, uint pitch, string face);
    [LibraryImport("gdi32.dll")][return: MarshalAs(UnmanagedType.Bool)] public static partial bool DeleteObject(nint obj);
    [LibraryImport("gdi32.dll")] public static partial nint CreateSolidBrush(uint color);
    [LibraryImport("gdi32.dll")] public static partial nint SelectObject(nint hdc, nint obj);
    [LibraryImport("gdi32.dll")] public static partial uint SetTextColor(nint hdc, uint color);
    [LibraryImport("gdi32.dll")] public static partial uint SetBkColor(nint hdc, uint color);
    [LibraryImport("gdi32.dll")] public static partial nint GetStockObject(int index);
    [LibraryImport("gdi32.dll")][return: MarshalAs(UnmanagedType.Bool)] public static partial bool RoundRect(nint hdc, int l, int t, int r, int b, int w, int h);

    [LibraryImport("uxtheme.dll", StringMarshalling = StringMarshalling.Utf16)] public static partial int SetWindowTheme(nint hwnd, string? app, string? idList);
    [LibraryImport("dwmapi.dll")] public static partial int DwmSetWindowAttribute(nint hwnd, uint attribute, in int value, uint size);

    [LibraryImport("kernel32.dll")][return: MarshalAs(UnmanagedType.Bool)] public static partial bool GetSystemTimes(out FileTime idle, out FileTime kernel, out FileTime user);
    [LibraryImport("kernel32.dll")][return: MarshalAs(UnmanagedType.Bool)] public static partial bool GetSystemPowerStatus(out PowerStatus status);
    [LibraryImport("kernel32.dll")][return: MarshalAs(UnmanagedType.Bool)] public static partial bool GlobalMemoryStatusEx(ref MemoryStatus status);
    [LibraryImport("kernel32.dll")][return: MarshalAs(UnmanagedType.Bool)] public static partial bool GetProcessTimes(nint process, out FileTime creation, out FileTime exit, out FileTime kernel, out FileTime user);
    [LibraryImport("kernel32.dll")] public static partial nint GetCurrentProcess();
    [LibraryImport("kernel32.dll")] public static partial nint GetModuleHandleW(nint name);

    [LibraryImport("iphlpapi.dll")] public static partial uint GetNetworkConnectivityHint(out ConnectivityHint hint);
    [LibraryImport("iphlpapi.dll")]
    public static partial uint NotifyNetworkConnectivityHintChange(delegate* unmanaged<nint, ConnectivityHint, void> callback, nint context, byte initial, out nint handle);
    [LibraryImport("iphlpapi.dll")] public static partial uint CancelMibChangeNotify2(nint handle);
}
