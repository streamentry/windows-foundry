using System.Security.Cryptography;

namespace DesktopOrganizer.Core;
public sealed record ShortcutItem(string Name, string Hash, bool Conflict);
public sealed record ShortcutPlan(string Source, string Destination, IReadOnlyList<ShortcutItem> Items);
public sealed record CopyResult(string Name, bool Copied, string State);

public static class ShortcutBackup
{
    private const int MaxBytes = 1_000_000;
    private const FileAttributes Excluded = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System;
    private static StringComparison Cmp => OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
    private static bool Supported(string name) => Path.GetExtension(name).Equals(".lnk", StringComparison.OrdinalIgnoreCase) || Path.GetExtension(name).Equals(".url", StringComparison.OrdinalIgnoreCase);
    private static string Folder(string value)
    {
        if (!Path.IsPathFullyQualified(value) || (OperatingSystem.IsWindows() && value.StartsWith(@"\\", StringComparison.Ordinal))) throw new ArgumentException("Use a full local folder path.");
        var info = new DirectoryInfo(Path.TrimEndingDirectorySeparator(Path.GetFullPath(value)));
        if (!info.Exists || info.Parent is null) throw new ArgumentException("Choose an existing non-root folder.");
        for (DirectoryInfo? dir = info; dir is not null; dir = dir.Parent)
            if ((dir.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Linked directories are unsupported.");
        return info.FullName;
    }
    private static byte[] Read(string path)
    {
        var info = new FileInfo(path);
        if ((info.Attributes & Excluded) != 0) throw new IOException("Linked, hidden or system file.");
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length > MaxBytes) throw new IOException("Shortcut exceeds size limit.");
        var bytes = new byte[checked((int)stream.Length)]; stream.ReadExactly(bytes);
        if (stream.ReadByte() != -1) throw new IOException("Shortcut changed during read.");
        return bytes;
    }
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    /// <summary>Hash of a shortcut as it is now, to confirm it has not changed since preview.</summary>
    public static string CurrentHash(string path) => Hash(Read(path));

    public static ShortcutPlan Preview(string source, string destination)
    {
        string a = Folder(source), b = Folder(destination);
        if (a.Equals(b,Cmp) || a.StartsWith(b+Path.DirectorySeparatorChar,Cmp) || b.StartsWith(a+Path.DirectorySeparatorChar,Cmp))
            throw new ArgumentException("Choose distinct non-overlapping folders.");
        var paths = Directory.EnumerateFiles(a).Where(Supported).Take(501).ToArray();
        if (paths.Length > 500) throw new ArgumentException("Use at most 500 shortcuts.");
        var items = new List<ShortcutItem>();
        foreach (string path in paths.OrderBy(x=>x,StringComparer.OrdinalIgnoreCase))
        {
            string name = Path.GetFileName(path), target = Path.Combine(b,name);
            items.Add(new(name,Hash(Read(path)),File.Exists(target)||Directory.Exists(target)));
        }
        return new(a,b,items.AsReadOnly());
    }

    public static IReadOnlyList<CopyResult> Apply(ShortcutPlan plan)
    {
        string a=Folder(plan.Source), b=Folder(plan.Destination);
        if (a.Equals(b,Cmp) || a.StartsWith(b+Path.DirectorySeparatorChar,Cmp) || b.StartsWith(a+Path.DirectorySeparatorChar,Cmp)) throw new ArgumentException("Folders overlap.");
        var results=new List<CopyResult>();
        foreach (var item in plan.Items)
        {
            bool created=false;
            string? target=null;
            try
            {
                if (item.Conflict) throw new IOException("Existing destination in preview; skipped.");
                if (item.Name != Path.GetFileName(item.Name) || !Supported(item.Name) || item.Name.Contains(':')) throw new IOException("Invalid shortcut name.");
                byte[] bytes=Read(Path.Combine(a,item.Name));
                if (Hash(bytes)!=item.Hash) throw new IOException("Source changed after preview.");
                target=Path.Combine(b,item.Name);
                using (var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                { created=true; output.Write(bytes); output.Flush(true); }
                if (Hash(Read(target))!=item.Hash) throw new IOException("Verification failed.");
                results.Add(new(item.Name,true,"Copied and hash verified"));
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                string state=ex.Message;
                if(created && target is not null) try { File.Delete(target); } catch(IOException) { state+="; partial file cleanup failed"; } catch(UnauthorizedAccessException) { state+="; partial file cleanup failed"; }
                results.Add(new(item.Name,false,state));
            }
        }
        return results.AsReadOnly();
    }
}
