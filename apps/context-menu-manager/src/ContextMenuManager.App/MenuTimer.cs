using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace ContextMenuManager.App;

/// <summary>
/// Helper mode of the app, run as a second process of the same exe (see Program): builds the right-click menu for one file the way Explorer does
/// (SHParseDisplayName, IShellFolder.GetUIObjectOf for IContextMenu, QueryContextMenu) and prints how long
/// each build took, in milliseconds. Third-party handlers load into this process, never into the app.
/// It never invokes a menu command. Usage: ContextMenuManager.App.exe --time-menu &lt;full file path&gt; &lt;repeats 3-20&gt;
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

    private static readonly Guid ShellFolderId = new("000214E6-0000-0000-C000-000000000046");
    private static readonly Guid ContextMenuId = new("000214E4-0000-0000-C000-000000000046");

    public static int Start(string[] args)
    {
        if (args.Length != 2 || !Path.IsPathFullyQualified(args[0]) || !File.Exists(args[0]) ||
            !int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out int repeats) || repeats is < 3 or > 20)
        {
            Console.Error.WriteLine("Usage: --time-menu <full path of an existing file> <repeats 3-20>");
            return 64;
        }
        int exit = 0;
        var thread = new Thread(() => exit = Run(args[0], repeats));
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
                void** folderTable = *(void***)folder;
                Guid contextMenu = ContextMenuId;
                // IShellFolder::GetUIObjectOf is slot 10 (IUnknown 0-2, then ParseDisplayName .. GetAttributesOf 3-9).
                hr = ((delegate* unmanaged[Stdcall]<nint, nint, uint, nint*, Guid*, nint, nint*, int>)folderTable[10])(folder, 0, 1, &child, &contextMenu, 0, &menuObject);
                if (hr < 0) { Console.Error.WriteLine($"The shell did not return a menu (0x{hr:X8})."); return 4; }
                menu = CreatePopupMenu();
                void** menuTable = *(void***)menuObject;
                // IContextMenu::QueryContextMenu is slot 3; CMF_NORMAL. Handlers' Initialize runs inside this call.
                ((delegate* unmanaged[Stdcall]<nint, nint, uint, uint, uint, uint, int>)menuTable[3])(menuObject, menu, 0, 1, 0x7FFF, 0);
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

    private static void Release(nint unknown)
    {
        if (unknown != 0) ((delegate* unmanaged[Stdcall]<nint, uint>)(*(void***)unknown)[2])(unknown);
    }
}
