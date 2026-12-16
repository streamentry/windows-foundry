using System.Diagnostics;
using System.Runtime.InteropServices;
using Clipbox.Core;

namespace Clipbox.App;

/// <summary>Reads who owns the clipboard and which signal formats it carries, without reading any data
/// except the 4-byte CanIncludeInClipboardHistory flag.</summary>
internal static partial class ClipboardSource
{
    private static readonly string[] SignalNames =
        ["ExcludeClipboardContentFromMonitorProcessing", "Clipboard Viewer Ignore"];
    private static readonly uint HistoryFormat = RegisterClipboardFormatW("CanIncludeInClipboardHistory");

    public static ClipboardOffer Describe(string? text)
    {
        var formats = SignalNames.Where(n => IsClipboardFormatAvailable(RegisterClipboardFormatW(n))).ToArray();
        return new ClipboardOffer(OwnerExe(), formats, HistoryOptOut(), text);
    }

    private static string? OwnerExe()
    {
        var owner = GetClipboardOwner();
        if (owner == 0) return null;
        _ = GetWindowThreadProcessId(owner, out var pid);
        if (pid == 0) return null;
        try { using var p = Process.GetProcessById((int)pid); return p.ProcessName + ".exe"; }
        catch (ArgumentException) { return null; }
        catch (InvalidOperationException) { return null; }
    }

    private static bool HistoryOptOut()
    {
        if (HistoryFormat == 0 || !IsClipboardFormatAvailable(HistoryFormat)) return false;
        // Present but unreadable counts as an opt-out: fail closed.
        if (!OpenClipboard(0)) return true;
        try
        {
            var h = GetClipboardData(HistoryFormat);
            if (h == 0 || GlobalSize(h) < 4) return true;
            var p = GlobalLock(h);
            if (p == 0) return true;
            try { return Marshal.ReadInt32(p) == 0; } finally { GlobalUnlock(h); }
        }
        finally { CloseClipboard(); }
    }

    public static uint Sequence => GetClipboardSequenceNumber();
    [LibraryImport("user32.dll")] private static partial uint GetClipboardSequenceNumber();
    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)] private static partial uint RegisterClipboardFormatW(string name);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool IsClipboardFormatAvailable(uint format);
    [LibraryImport("user32.dll")] private static partial nint GetClipboardOwner();
    [LibraryImport("user32.dll")] private static partial uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [LibraryImport("user32.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static partial bool OpenClipboard(nint owner);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool CloseClipboard();
    [LibraryImport("user32.dll")] private static partial nint GetClipboardData(uint format);
    [LibraryImport("kernel32.dll")] private static partial nint GlobalLock(nint h);
    [LibraryImport("kernel32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool GlobalUnlock(nint h);
    [LibraryImport("kernel32.dll")] private static partial nuint GlobalSize(nint h);
}
