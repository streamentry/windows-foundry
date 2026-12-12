using System.Security.Cryptography;

namespace DuplicateFinder.Core;

public sealed record AuditRow(string Incoming, string State, string? Match);
public sealed record AuditResult(IReadOnlyList<AuditRow> Rows, IReadOnlyList<string> Errors, int ArchiveHashed);

public static class ImportAudit
{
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

    private static string[] Files(string folder)
    {
        var result = Directory.EnumerateFiles(folder).Where(p => Extensions.Contains(Path.GetExtension(p))).Take(2001).ToArray();
        if (result.Length > 2000) throw new ArgumentException("Use at most 2,000 supported files per folder.");
        return result.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray();
    }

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

    public static AuditResult Compare(string incomingPath, string archivePath, CancellationToken token = default)
    {
        string incoming = Folder(incomingPath), archive = Folder(archivePath);
        if (Contains(incoming, archive) || Contains(archive, incoming)) throw new ArgumentException("Choose separate non-overlapping folders.");
        var known = new Dictionary<string, string>(StringComparer.Ordinal);
        var errors = new List<string>();
        int archiveHashed = 0;
        foreach (string file in Files(archive))
        {
            token.ThrowIfCancellationRequested();
            try { known.TryAdd(Fingerprint(file, token), Path.GetFileName(file)); archiveHashed++; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { errors.Add("Archive: " + Path.GetFileName(file) + " — " + ex.Message); }
        }
        var rows = new List<AuditRow>();
        foreach (string file in Files(incoming))
        {
            token.ThrowIfCancellationRequested();
            string name = Path.GetFileName(file);
            try
            {
                string key = Fingerprint(file, token);
                rows.Add(known.TryGetValue(key, out string? match)
                    ? new(name, "Exact hash match", match)
                    : new(name, "No match in scanned archive", null));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { rows.Add(new(name, "Unreadable / skipped", null)); errors.Add("Incoming: " + name + " — " + ex.Message); }
        }
        return new(rows.AsReadOnly(), errors.AsReadOnly(), archiveHashed);
    }
}
