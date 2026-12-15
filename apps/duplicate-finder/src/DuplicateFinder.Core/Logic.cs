using System.Security.Cryptography;

namespace DuplicateFinder.Core;

public sealed record AuditRow(string Incoming, string State, string? Match);

public sealed record AuditResult(IReadOnlyList<AuditRow> Rows, IReadOnlyList<string> Errors, int ArchiveHashed)
{
    /// <summary>Supported photo/video files found anywhere under the archive folder.</summary>
    public int ArchiveScanned { get; init; }
    /// <summary>Archive folders read, including the archive folder itself.</summary>
    public int ArchiveFolders { get; init; }
}

public static class ImportAudit
{
    public const int MaxIncoming = 2000;
    public const int MaxArchive = 50000;
    public const string Matched = "Exact hash match";
    public const string Missing = "No match in scanned archive";
    public const string Skipped = "Unreadable / skipped";

    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    { ".jpg", ".jpeg", ".png", ".heic", ".heif", ".webp", ".gif", ".tif", ".tiff", ".dng", ".cr2", ".nef", ".arw", ".mp4", ".mov" };
    private const FileAttributes Excluded = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System;

    private static string Folder(string path)
    {
        if (!Path.IsPathFullyQualified(path)) throw new ArgumentException("Enter a full local folder path.");
        var dir = new DirectoryInfo(Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)));
        if (!dir.Exists || dir.Parent is null) throw new ArgumentException("Choose an existing non-root folder.");
        for (DirectoryInfo? current = dir; current is not null; current = current.Parent)
            if ((current.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Linked folders are unsupported.");
        if (OperatingSystem.IsWindows() && path.StartsWith(@"\\", StringComparison.Ordinal)) throw new ArgumentException("Network folders are unsupported.");
        return dir.FullName;
    }

    private static bool Contains(string a, string b)
    {
        var cmp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return a.Equals(b, cmp) || b.StartsWith(a + Path.DirectorySeparatorChar, cmp);
    }

    /// <summary>
    /// Walks <paramref name="root"/> and its subfolders without following links. Hidden, system,
    /// linked and unreadable folders are not entered; each one is reported so a "missing" result
    /// never silently covers a folder that was not read.
    /// </summary>
    private static (string[] Files, int Folders) Files(string root, int limit, string label, List<string> errors, CancellationToken token)
    {
        var found = new List<string>();
        var pending = new Stack<string>();
        pending.Push(root);
        int folders = 0;
        while (pending.Count > 0)
        {
            token.ThrowIfCancellationRequested();
            string dir = pending.Pop();
            string[] files, subdirs;
            try
            {
                files = Directory.GetFiles(dir);
                subdirs = Directory.GetDirectories(dir);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors.Add($"{label} folder not read: {Relative(root, dir)} — {ex.Message}");
                continue;
            }
            folders++;
            foreach (string file in files)
            {
                if (!Extensions.Contains(Path.GetExtension(file))) continue;
                if (found.Count == limit) throw new ArgumentException($"Use at most {limit:N0} supported files in the {label.ToLowerInvariant()} folder.");
                found.Add(file);
            }
            foreach (string sub in subdirs)
            {
                FileAttributes attributes;
                try { attributes = File.GetAttributes(sub); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                { errors.Add($"{label} folder not read: {Relative(root, sub)} — {ex.Message}"); continue; }
                if ((attributes & Excluded) != 0) errors.Add($"{label} folder skipped (hidden, system or linked): {Relative(root, sub)}");
                else pending.Push(sub);
            }
        }
        return (found.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray(), folders);
    }

    private static string Relative(string root, string path) => Path.GetRelativePath(root, path);

    private static string Fingerprint(string path, CancellationToken token)
    {
        var info = new FileInfo(path);
        if ((info.Attributes & Excluded) != 0) throw new IOException("Hidden, system or linked file skipped.");
        long length = info.Length;
        DateTime write = info.LastWriteTimeUtc;
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 128 * 1024, FileOptions.SequentialScan);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[128 * 1024];
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            token.ThrowIfCancellationRequested();
            hash.AppendData(buffer, 0, read);
        }
        info.Refresh();
        if (!info.Exists || info.Length != length || info.LastWriteTimeUtc != write) throw new IOException("File changed during scan.");
        return length + ":" + Convert.ToHexString(hash.GetHashAndReset());
    }

    /// <summary>
    /// Read-only: reports, for every supported file under <paramref name="incomingPath"/>, whether a
    /// byte-identical (SHA-256) copy exists anywhere under <paramref name="archivePath"/>. Only archive
    /// files whose size equals an incoming file's size are hashed, since no other file can match.
    /// </summary>
    public static AuditResult Compare(string incomingPath, string archivePath, CancellationToken token = default)
    {
        string incoming = Folder(incomingPath), archive = Folder(archivePath);
        if (Contains(incoming, archive) || Contains(archive, incoming)) throw new ArgumentException("Choose separate non-overlapping folders.");
        var errors = new List<string>();
        var (incomingFiles, _) = Files(incoming, MaxIncoming, "Incoming", errors, token);
        var (archiveFiles, archiveFolders) = Files(archive, MaxArchive, "Archive", errors, token);

        var keys = new Dictionary<string, string>(StringComparer.Ordinal);
        var sizes = new HashSet<long>();
        foreach (string file in incomingFiles)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                string key = Fingerprint(file, token);
                keys[file] = key;
                sizes.Add(long.Parse(key.AsSpan(0, key.IndexOf(':')), System.Globalization.CultureInfo.InvariantCulture));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { errors.Add("Incoming: " + Relative(incoming, file) + " — " + ex.Message); }
        }

        var known = new Dictionary<string, string>(StringComparer.Ordinal);
        int archiveHashed = 0;
        foreach (string file in archiveFiles)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                if (!sizes.Contains(new FileInfo(file).Length)) continue;
                known.TryAdd(Fingerprint(file, token), Relative(archive, file));
                archiveHashed++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { errors.Add("Archive: " + Relative(archive, file) + " — " + ex.Message); }
        }

        var rows = new List<AuditRow>(incomingFiles.Length);
        foreach (string file in incomingFiles)
        {
            string name = Relative(incoming, file);
            if (!keys.TryGetValue(file, out string? key)) rows.Add(new(name, Skipped, null));
            else if (known.TryGetValue(key, out string? match)) rows.Add(new(name, Matched, match));
            else rows.Add(new(name, Missing, null));
        }
        return new(rows.AsReadOnly(), errors.AsReadOnly(), archiveHashed) { ArchiveScanned = archiveFiles.Length, ArchiveFolders = archiveFolders };
    }
}
