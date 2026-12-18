using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace DesktopOrganizer.App;

/// <summary>
/// Reads and writes .lnk files with the Windows ShellLink object. Targets are read as stored (raw path, never resolved,
/// never executed). Writing loads the original, changes only target, working folder and a matching icon path, and saves
/// to a new file; the original is never written.
/// </summary>
internal static partial class ShellLinkFile
{
    private static readonly Guid ClsidShellLink = new("00021401-0000-0000-C000-000000000046");
    private const uint SlgpRawPath = 0x4, ClsctxInproc = 0x1;
    private const int MaxPath = 32768;

    [GeneratedComInterface, Guid("000214F9-0000-0000-C000-000000000046")]
    internal unsafe partial interface IShellLinkW
    {
        void GetPath(char* file, int size, nint findData, uint flags);
        void GetIDList(out nint idList);
        void SetIDList(nint idList);
        void GetDescription(char* name, int size);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);
        void GetWorkingDirectory(char* dir, int size);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string dir);
        void GetArguments(char* args, int size);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
        void GetHotkey(out ushort hotkey);
        void SetHotkey(ushort hotkey);
        void GetShowCmd(out int showCmd);
        void SetShowCmd(int showCmd);
        void GetIconLocation(char* iconPath, int size, out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string iconPath, int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string relativePath, uint reserved);
        void Resolve(nint hwnd, uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
    }

    [GeneratedComInterface, Guid("0000010B-0000-0000-C000-000000000046")]
    internal partial interface IPersistFile
    {
        void GetClassID(out Guid classId);
        [PreserveSig] int IsDirty();
        void Load([MarshalAs(UnmanagedType.LPWStr)] string fileName, uint mode);
        void Save([MarshalAs(UnmanagedType.LPWStr)] string? fileName, [MarshalAs(UnmanagedType.Bool)] bool remember);
        void SaveCompleted([MarshalAs(UnmanagedType.LPWStr)] string fileName);
        void GetCurFile(out nint fileName);
    }

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(in Guid clsid, nint outer, uint context, in Guid iid, out nint instance);

    private static IShellLinkW Create()
    {
        Guid iid = typeof(IShellLinkW).GUID;
        int hr = CoCreateInstance(ClsidShellLink, 0, ClsctxInproc, iid, out nint ptr);
        if (hr < 0) throw new IOException($"Windows could not open shortcuts (0x{hr:X8}).");
        try { return (IShellLinkW)new StrategyBasedComWrappers().GetOrCreateObjectForComInstance(ptr, CreateObjectFlags.None); }
        finally { Marshal.Release(ptr); }
    }

    private unsafe delegate void Getter(char* buffer, int size);

    private static unsafe string Text(Getter get)
    {
        char[] buffer = new char[MaxPath];
        fixed (char* p = buffer) get(p, buffer.Length);
        int end = Array.IndexOf(buffer, '\0');
        return new string(buffer, 0, end < 0 ? buffer.Length : end);
    }

    private static IShellLinkW Load(string path)
    {
        var link = Create();
        ((IPersistFile)link).Load(path, 0); // STGM_READ
        return link;
    }

    /// <summary>The stored target and working folder. Shortcuts to shell items without a file path return an empty target.</summary>
    public static unsafe (string Target, string WorkingDirectory) Read(string path)
    {
        var link = Load(path);
        string target = "";
        try { unsafe { target = Text((b, n) => link.GetPath(b, n, 0, SlgpRawPath)); } } catch (COMException) { }
        return (Environment.ExpandEnvironmentVariables(target), Environment.ExpandEnvironmentVariables(Text((b, n) => link.GetWorkingDirectory(b, n))));
    }

    /// <summary>Saves a repaired copy of <paramref name="source"/> to the new file <paramref name="destination"/>, then reads it back.</summary>
    public static unsafe void WriteRepaired(string source, string destination, string oldTarget, string newTarget, string? newWorkingDirectory)
    {
        if (File.Exists(destination) || Directory.Exists(destination)) throw new IOException("Existing destination; skipped.");
        var link = Load(source);
        link.SetPath(newTarget);
        if (newWorkingDirectory is not null) link.SetWorkingDirectory(newWorkingDirectory);
        int index = 0;
        string icon = Text((b, n) => link.GetIconLocation(b, n, out index));
        if (icon.Length > 0 && Environment.ExpandEnvironmentVariables(icon).Equals(oldTarget, StringComparison.OrdinalIgnoreCase))
            link.SetIconLocation(newTarget, index);
        ((IPersistFile)link).Save(destination, false);
        var (saved, _) = Read(destination);
        if (!saved.Equals(newTarget, StringComparison.OrdinalIgnoreCase))
        {
            try { File.Delete(destination); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw new IOException("The repaired shortcut did not read back correctly; removed.");
        }
    }
}
