using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ContextMenuManager.App;

/// <summary>
/// Helper mode of the app, run as a second process of the same exe (see Program). It prints how long each build took, in
/// milliseconds. With only a file, it builds the whole right-click menu the way Explorer does (SHParseDisplayName,
/// IShellFolder.GetUIObjectOf for IContextMenu, QueryContextMenu). With a handler's CLSID and class as well, it loads that
/// one handler and makes the calls Explorer makes to it (create, IShellExtInit.Initialize, QueryContextMenu).
/// Third-party handlers load into this process, never into the app. It never invokes a menu command.
/// Usage: ContextMenuManager.App.exe --time-menu &lt;full file path&gt; &lt;repeats 3-20&gt; [&lt;clsid&gt; &lt;registry class&gt;]
/// </summary>
internal static unsafe partial class MenuTimer
{
    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHParseDisplayName(string name, nint bindContext, out nint pidl, uint attributesIn, out uint attributesOut);
    [LibraryImport("shell32.dll")]
    private static partial int SHBindToParent(nint pidl, in Guid riid, out nint folder, out nint childPidl);
    [LibraryImport("user32.dll")]
    private static partial nint CreatePopupMenu();
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyMenu(nint menu);
    [LibraryImport("ole32.dll")]
    private static partial void CoTaskMemFree(nint memory);

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(in Guid clsid, nint outer, uint context, in Guid riid, out nint instance);

    private static readonly Guid ShellFolderId = new("000214E6-0000-0000-C000-000000000046");
    private static readonly Guid ContextMenuId = new("000214E4-0000-0000-C000-000000000046");
    private static readonly Guid ShellExtInitId = new("000214E8-0000-0000-C000-000000000046");
    private static readonly Guid DataObjectId = new("0000010E-0000-0000-C000-000000000046");

    public static int Start(string[] args)
    {
        Guid handler = default;
        if (args.Length is not (2 or 4) || !Path.IsPathFullyQualified(args[0]) || !File.Exists(args[0]) ||
            !int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out int repeats) || repeats is < 3 or > 20 ||
            (args.Length == 4 && !Guid.TryParse(args[2], out handler)))
        {
            Console.Error.WriteLine("Usage: --time-menu <full path of an existing file> <repeats 3-20> [<clsid> <registry class>]");
            return 64;
        }
        int exit = 0;
        var thread = new Thread(() => exit = args.Length == 4 ? RunHandler(args[0], repeats, handler, args[3]) : Run(args[0], repeats));
        thread.SetApartmentState(ApartmentState.STA); // shell handlers expect a single-threaded apartment, as in Explorer
        thread.Start();
        thread.Join();
        return exit;
    }

    private static int Run(string file, int repeats)
    {
        for (int i = 0; i < repeats; i++)
        {
            long start = Stopwatch.GetTimestamp();
            int hr = SHParseDisplayName(file, 0, out nint pidl, 0, out _);
            if (hr < 0) { Console.Error.WriteLine($"Could not open the file in the shell (0x{hr:X8})."); return 2; }
            nint folder = 0, menuObject = 0, menu = 0;
            try
            {
                hr = SHBindToParent(pidl, ShellFolderId, out folder, out nint child);
                if (hr < 0) { Console.Error.WriteLine($"Could not open the file's folder (0x{hr:X8})."); return 3; }
                hr = GetUiObject(folder, child, ContextMenuId, out menuObject);
                if (hr < 0) { Console.Error.WriteLine($"The shell did not return a menu (0x{hr:X8})."); return 4; }
                menu = CreatePopupMenu();
                QueryMenu(menuObject, menu); // handlers are initialized inside GetUIObjectOf and this call
                Console.WriteLine(Stopwatch.GetElapsedTime(start).TotalMilliseconds.ToString("F1", CultureInfo.InvariantCulture));
            }
            finally
            {
                if (menu != 0) DestroyMenu(menu);
                Release(menuObject);
                Release(folder);
                CoTaskMemFree(pidl);
            }
        }
        return 0;
    }

    /// <summary>Times one handler alone. Getting the file from the shell is not part of the time.</summary>
    private static int RunHandler(string file, int repeats, Guid clsid, string registryClass)
    {
        int hr = SHParseDisplayName(file, 0, out nint pidl, 0, out _);
        if (hr < 0) { Console.Error.WriteLine($"Could not open the file in the shell (0x{hr:X8})."); return 2; }
        nint folder = 0, data = 0;
        try
        {
            hr = SHBindToParent(pidl, ShellFolderId, out folder, out nint child);
            if (hr >= 0) hr = GetUiObject(folder, child, DataObjectId, out data);
            if (hr < 0) { Console.Error.WriteLine($"Could not open the file in its folder (0x{hr:X8})."); return 3; }
            using var classKey = Registry.ClassesRoot.OpenSubKey(registryClass);
            nint key = classKey?.Handle.DangerousGetHandle() ?? 0;
            for (int i = 0; i < repeats; i++)
            {
                nint handler = 0, init = 0, menuObject = 0, menu = 0;
                try
                {
                    menu = CreatePopupMenu();
                    long start = Stopwatch.GetTimestamp();
                    hr = CoCreateInstance(clsid, 0, 1, IUnknownId, out handler); // CLSCTX_INPROC_SERVER
                    if (hr < 0) { Console.Error.WriteLine($"could not be loaded (0x{hr:X8})"); return 5; }
                    // A handler may refuse this file; Explorer then leaves it out, and the time it took still counts.
                    if (QueryInterface(handler, ShellExtInitId, out init) >= 0)
                        hr = ((delegate* unmanaged[Stdcall]<nint, nint, nint, nint, int>)(*(void***)init)[3])(init, 0, data, key);
                    if (hr >= 0 && QueryInterface(handler, ContextMenuId, out menuObject) >= 0) QueryMenu(menuObject, menu);
                    Console.WriteLine(Stopwatch.GetElapsedTime(start).TotalMilliseconds.ToString("F1", CultureInfo.InvariantCulture));
                }
                finally
                {
                    if (menu != 0) DestroyMenu(menu);
                    Release(menuObject);
                    Release(init);
                    Release(handler);
                }
            }
        }
        finally
        {
            Release(data);
            Release(folder);
            CoTaskMemFree(pidl);
        }
        return 0;
    }

    private static readonly Guid IUnknownId = new("00000000-0000-0000-C000-000000000046");

    // IShellFolder::GetUIObjectOf is slot 10 (IUnknown 0-2, then ParseDisplayName .. GetAttributesOf 3-9).
    private static int GetUiObject(nint folder, nint child, Guid riid, out nint result)
    {
        nint found = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, nint, uint, nint*, Guid*, nint, nint*, int>)(*(void***)folder)[10])(folder, 0, 1, &child, &riid, 0, &found);
        result = found;
        return hr;
    }

    // IContextMenu::QueryContextMenu is slot 3; CMF_NORMAL.
    private static void QueryMenu(nint menuObject, nint menu) =>
        ((delegate* unmanaged[Stdcall]<nint, nint, uint, uint, uint, uint, int>)(*(void***)menuObject)[3])(menuObject, menu, 0, 1, 0x7FFF, 0);

    private static int QueryInterface(nint unknown, Guid riid, out nint result)
    {
        nint found = 0;
        int hr = ((delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)(*(void***)unknown)[0])(unknown, &riid, &found);
        result = hr < 0 ? 0 : found;
        return hr;
    }

    private static void Release(nint unknown)
    {
        if (unknown != 0) ((delegate* unmanaged[Stdcall]<nint, uint>)(*(void***)unknown)[2])(unknown);
    }
}
