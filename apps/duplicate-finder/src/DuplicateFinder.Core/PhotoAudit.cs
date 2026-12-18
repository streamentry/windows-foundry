using System.Security.Cryptography;

namespace DuplicateFinder.Core;

public sealed record PhotoAuditResult(IReadOnlyList<Review> Reviews, int ArchiveFiles, IReadOnlyList<string> Notes);

/// <summary>Runs <see cref="PhotoReview"/> over two folders (with their subfolders), reading files only.</summary>
public static class PhotoAudit
{
    public static readonly IReadOnlySet<string> Extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    { ".jpg", ".jpeg", ".png", ".heic", ".heif", ".webp", ".gif", ".tif", ".tiff", ".dng", ".cr2", ".cr3", ".nef", ".arw", ".orf", ".rw2", ".raf", ".mp4", ".mov" };
    public const int FileLimit = 50_000;
    private const FileAttributes Excluded = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System;
    private const FileAttributes NotLocal = FileAttributes.Offline | (FileAttributes)0x40000 | (FileAttributes)0x400000;

    public static string ValidateFolder(string path)
    {
        if (!Path.IsPathFullyQualified(path)) throw new ArgumentException("Enter a full local folder path.");
        if (path.StartsWith(@"\\", StringComparison.Ordinal)) throw new ArgumentException("Network folders are unsupported.");
        var dir = new DirectoryInfo(Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)));
        if (!dir.Exists || dir.Parent is null) throw new ArgumentException("Choose an existing non-root folder.");
        for (DirectoryInfo? current = dir; current is not null; current = current.Parent)
            if ((current.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Linked folders are unsupported.");
        return dir.FullName;
    }

    private static bool Inside(string parent, string child) =>
        child.Equals(parent, StringComparison.OrdinalIgnoreCase) || child.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    /// <summary>Supported files under a folder. Linked, hidden, system and cloud-only items are listed in notes, not read.</summary>
    public static IReadOnlyList<string> Files(string root, List<string> notes, string label)
    {
        var files = new List<string>();
        var pending = new Stack<string>([root]);
        while (pending.Count > 0)
        {
            string dir = pending.Pop();
            IEnumerable<FileSystemInfo> entries;
            try { entries = new DirectoryInfo(dir).EnumerateFileSystemInfos().ToArray(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { notes.Add($"{label}: folder {Path.GetRelativePath(root, dir)} could not be listed: {ex.Message}"); continue; }
            foreach (var entry in entries)
            {
                if ((entry.Attributes & Excluded) != 0) { notes.Add($"{label}: {Path.GetRelativePath(root, entry.FullName)} skipped (linked, hidden or system)"); continue; }
                if (entry is DirectoryInfo) { pending.Push(entry.FullName); continue; }
                if (!Extensions.Contains(entry.Extension)) continue;
                if ((entry.Attributes & NotLocal) != 0) { notes.Add($"{label}: {Path.GetRelativePath(root, entry.FullName)} is stored only in the cloud; not downloaded or compared"); continue; }
                if (files.Count >= FileLimit) throw new ArgumentException($"Use at most {FileLimit:N0} supported files per folder.");
                files.Add(entry.FullName);
            }
        }
        files.Sort(StringComparer.OrdinalIgnoreCase);
        return files;
    }

    public static string Sha256(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 256 * 1024, FileOptions.SequentialScan);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    public static bool SameBytes(string a, string b)
    {
        using var x = new FileStream(a, FileMode.Open, FileAccess.Read, FileShare.Read, 256 * 1024, FileOptions.SequentialScan);
        using var y = new FileStream(b, FileMode.Open, FileAccess.Read, FileShare.Read, 256 * 1024, FileOptions.SequentialScan);
        if (x.Length != y.Length) return false;
        var bx = new byte[256 * 1024];
        var by = new byte[256 * 1024];
        while (true)
        {
            int n = x.Read(bx, 0, bx.Length);
            if (n == 0) return true;
            y.ReadExactly(by, 0, n);
            if (!bx.AsSpan(0, n).SequenceEqual(by.AsSpan(0, n))) return false;
        }
    }

    public static async Task<PhotoAuditResult> RunAsync(string incomingFolder, string archiveFolder,
        Func<string, CancellationToken, Task<PhotoFacts>> read, IProgress<string>? progress = null, CancellationToken token = default)
    {
        string incoming = ValidateFolder(incomingFolder), archive = ValidateFolder(archiveFolder);
        if (Inside(incoming, archive) || Inside(archive, incoming)) throw new ArgumentException("Choose separate folders; neither may be inside the other.");
        var notes = new List<string>();
        var archiveFiles = Files(archive, notes, "Archive");
        var incomingFiles = Files(incoming, notes, "Import");
        var archiveFacts = new List<PhotoFacts>(archiveFiles.Count);
        for (int i = 0; i < archiveFiles.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            if (i % 25 == 0) progress?.Report($"Reading archive {i + 1} of {archiveFiles.Count}");
            archiveFacts.Add(await read(archiveFiles[i], token).ConfigureAwait(false));
        }
        notes.AddRange(archiveFacts.Where(f => f.Unreadable).Select(f => $"Archive: {Path.GetRelativePath(archive, f.Path)} could not be read: {f.ReadNote}"));
        var incomingFacts = new List<PhotoFacts>(incomingFiles.Count);
        for (int i = 0; i < incomingFiles.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            if (i % 25 == 0) progress?.Report($"Reading import {i + 1} of {incomingFiles.Count}");
            incomingFacts.Add(await read(incomingFiles[i], token).ConfigureAwait(false));
        }
        progress?.Report("Comparing");
        string Name(string path) => Inside(incoming, path) ? Path.GetRelativePath(incoming, path) : Path.GetRelativePath(archive, path);
        var reviews = PhotoReview.Classify(incomingFacts, archiveFacts, Sha256, SameBytes, Name, token);
        return new(reviews, archiveFiles.Count, notes);
    }
}
