namespace LocalSearch.Core;

public sealed record ScannedSearchResult(IReadOnlyList<PageHit> Hits, IReadOnlyList<FileCoverage> Coverage, bool Truncated);

/// <summary>Searches scanned documents (PDF, TIFF, PNG, JPEG) in one folder the user chose, page by page.</summary>
public static class ScannedSearch
{
    public static readonly IReadOnlySet<string> Extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".pdf", ".tif", ".tiff", ".png", ".jpg", ".jpeg" };
    public const int FileLimit = 2000, HitLimit = 1000;
    public const long ByteLimit = 300L * 1024 * 1024;

    // Cloud files that are not on this PC. Opening them would download them, so they are listed and skipped.
    private const FileAttributes RecallOnOpen = (FileAttributes)0x40000, RecallOnDataAccess = (FileAttributes)0x400000;
    private const FileAttributes NotLocal = FileAttributes.Offline | RecallOnOpen | RecallOnDataAccess;

    /// <summary>Candidate documents, plus coverage entries for documents that will not be read and why.</summary>
    public static (IReadOnlyList<string> Files, IReadOnlyList<FileCoverage> Skipped, bool Truncated) Scope(string folder, bool includeSubfolders)
    {
        if (!Path.IsPathFullyQualified(folder)) throw new ArgumentException("Enter a complete folder path.");
        var root = new DirectoryInfo(Path.GetFullPath(folder));
        if (!root.Exists || root.Parent is null) throw new ArgumentException("Choose an existing non-root folder.");
        if (folder.StartsWith(@"\\", StringComparison.Ordinal)) throw new ArgumentException("Network folders are unsupported.");
        for (DirectoryInfo? current = root; current is not null; current = current.Parent)
            if ((current.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Linked folders are unsupported.");

        var files = new List<string>();
        var skipped = new List<FileCoverage>();
        bool truncated = false;
        var pending = new Stack<DirectoryInfo>([root]);
        while (pending.Count > 0 && !truncated)
        {
            var dir = pending.Pop();
            IEnumerable<FileSystemInfo> entries;
            try { entries = dir.EnumerateFileSystemInfos().OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToArray(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { skipped.Add(new(Relative(root, dir.FullName) + Path.DirectorySeparatorChar, null, null, [], "folder could not be listed: " + ex.Message)); continue; }
            foreach (var entry in entries)
            {
                string name = Relative(root, entry.FullName);
                if (entry is DirectoryInfo sub)
                {
                    if (!includeSubfolders) continue;
                    if ((sub.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System)) != 0)
                        skipped.Add(new(name + Path.DirectorySeparatorChar, null, null, [], "linked, hidden or system folder not searched"));
                    else pending.Push(sub);
                    continue;
                }
                if (!Extensions.Contains(entry.Extension)) continue;
                var file = (FileInfo)entry;
                if ((file.Attributes & NotLocal) != 0) skipped.Add(new(name, null, null, [], "stored only in the cloud; not downloaded"));
                else if ((file.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System)) != 0) skipped.Add(new(name, null, null, [], "linked, hidden or system file"));
                else if (file.Length > ByteLimit) skipped.Add(new(name, null, null, [], "larger than 300 MB"));
                else if (files.Count >= FileLimit) { truncated = true; break; }
                else files.Add(file.FullName);
            }
        }
        return (files, skipped, truncated);
    }

    private static string Relative(DirectoryInfo root, string path) => Path.GetRelativePath(root.FullName, path);

    public static async Task<ScannedSearchResult> RunAsync(string folder, bool includeSubfolders, string query,
        Func<string, CancellationToken, Task<DocumentResult>> read, IProgress<string>? progress = null, CancellationToken token = default)
    {
        if (IdMatcher.Normalize(query).Length < IdMatcher.MinimumLength) throw new ArgumentException($"Enter at least {IdMatcher.MinimumLength} letters or digits.");
        var (files, skipped, truncated) = Scope(folder, includeSubfolders);
        var coverage = new List<FileCoverage>(skipped);
        var hits = new List<PageHit>();
        for (int i = 0; i < files.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            string name = Path.GetRelativePath(folder, files[i]);
            progress?.Report($"Reading {i + 1} of {files.Count}: {name}");
            var document = await read(files[i], token).ConfigureAwait(false);
            coverage.Add(document.Coverage with { File = name });
            foreach (var page in document.Pages)
                foreach (var hit in IdMatcher.Search(name, document.Coverage.Sha256 ?? "", page, query))
                {
                    if (hits.Count >= HitLimit) { truncated = true; break; }
                    hits.Add(hit);
                }
        }
        return new(EvidenceReport.Rank(hits), coverage, truncated);
    }
}
