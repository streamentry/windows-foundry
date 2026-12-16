using System.Runtime.InteropServices;
using WorkspaceRestore.Core;

namespace WorkspaceRestore.App;

/// <summary>
/// Lists what is on screen: every visible top-level window title, plus the tab names inside File Explorer and Notepad
/// windows (one window can hold several folders or files as tabs). Read-only: it never focuses, moves or closes a window.
/// UI Automation is called through raw COM vtable slots from UIAutomationCore's type library (Native AOT safe).
/// Call from a background (MTA) thread.
/// </summary>
internal static unsafe partial class ScreenViews
{
    private static readonly Guid ClsidCuiAutomation = new("ff48dba4-60ef-4201-aa87-54103eef594e");
    private static readonly Guid IidIuiAutomation = new("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee");
    private const int TabItemControlType = 50019, TreeScopeDescendants = 4, MaxElements = 4000;

    [LibraryImport("ole32.dll")] private static partial int CoInitializeEx(nint reserved, uint flags);
    [LibraryImport("ole32.dll")] private static partial int CoCreateInstance(in Guid clsid, nint outer, uint context, in Guid iid, out nint ppv);
    [LibraryImport("user32.dll")] private static partial nint GetTopWindow(nint parent);
    [LibraryImport("user32.dll")] private static partial nint GetWindow(nint window, uint command);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool IsWindowVisible(nint window);
    [LibraryImport("user32.dll", EntryPoint = "GetWindowTextW")] private static partial int GetWindowText(nint window, char* text, int max);
    [LibraryImport("user32.dll", EntryPoint = "GetClassNameW")] private static partial int GetClassName(nint window, char* text, int max);

    private static nint* Vtbl(nint p) => *(nint**)p;
    private static void Release(nint p) { if (p != 0) ((delegate* unmanaged[Stdcall]<nint, uint>)Vtbl(p)[2])(p); }

    public static IReadOnlyList<OpenView> Snapshot()
    {
        var views = new List<OpenView>();
        var tabbed = new List<(nint Hwnd, string Class)>();
        char* t = stackalloc char[1024]; char* c = stackalloc char[256];
        for (nint h = GetTopWindow(0); h != 0; h = GetWindow(h, 2))
        {
            if (!IsWindowVisible(h)) continue;
            int tl = GetWindowText(h, t, 1024), cl = GetClassName(h, c, 256);
            if (cl <= 0) continue;
            string cls = new(c, 0, cl);
            if (tl > 0) views.Add(new(cls, new string(t, 0, tl)));
            if (cls is "CabinetWClass" or "Notepad") tabbed.Add((h, cls));
        }
        if (tabbed.Count == 0) return views;
        _ = CoInitializeEx(0, 0);
        if (CoCreateInstance(ClsidCuiAutomation, 0, 1, IidIuiAutomation, out nint automation) < 0) return views;
        nint condition = 0;
        try
        {
            ((delegate* unmanaged[Stdcall]<nint, nint*, int>)Vtbl(automation)[21])(automation, &condition);
            if (condition == 0) return views;
            foreach (var (hwnd, cls) in tabbed) views.AddRange(Tabs(automation, condition, hwnd, cls));
        }
        finally { Release(condition); Release(automation); }
        return views;
    }

    private static List<OpenView> Tabs(nint automation, nint condition, nint hwnd, string cls)
    {
        var found = new List<OpenView>();
        nint root = 0, array = 0;
        try
        {
            if (((delegate* unmanaged[Stdcall]<nint, nint, nint*, int>)Vtbl(automation)[6])(automation, hwnd, &root) < 0 || root == 0) return found;
            if (((delegate* unmanaged[Stdcall]<nint, int, nint, nint*, int>)Vtbl(root)[6])(root, TreeScopeDescendants, condition, &array) < 0 || array == 0) return found;
            int count = 0;
            if (((delegate* unmanaged[Stdcall]<nint, int*, int>)Vtbl(array)[3])(array, &count) < 0) return found;
            for (int i = 0; i < count && i < MaxElements; i++)
            {
                nint e = 0;
                if (((delegate* unmanaged[Stdcall]<nint, int, nint*, int>)Vtbl(array)[4])(array, i, &e) < 0 || e == 0) continue;
                try
                {
                    int type = 0; nint bstr = 0;
                    if (((delegate* unmanaged[Stdcall]<nint, int*, int>)Vtbl(e)[21])(e, &type) < 0 || type != TabItemControlType) continue;
                    if (((delegate* unmanaged[Stdcall]<nint, nint*, int>)Vtbl(e)[23])(e, &bstr) < 0 || bstr == 0) continue;
                    try { found.Add(new(cls, Marshal.PtrToStringBSTR(bstr))); } finally { Marshal.FreeBSTR(bstr); }
                }
                finally { Release(e); }
            }
        }
        finally { Release(array); Release(root); }
        return found;
    }
}
