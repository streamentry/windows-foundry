using System.Text;

namespace LocalSearch.Core;

public sealed record Evidence(string File, int Line, string Text);
public sealed record SearchResult(IReadOnlyList<Evidence> Hits, IReadOnlyList<string> Skipped, int Scanned, bool Truncated);

public static class EvidenceSearch
{
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase) { ".txt", ".md", ".csv", ".log" };
    private const int FileLimit = 1000, ByteLimit = 2 * 1024 * 1024, HitLimit = 500;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static SearchResult Find(string folder, string query, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Length > 256) throw new ArgumentException("Enter a search term of 1–256 characters.");
        if (!Path.IsPathFullyQualified(folder)) throw new ArgumentException("Enter a complete folder path.");
        var root = new DirectoryInfo(Path.GetFullPath(folder));
        if (!root.Exists || root.Parent is null) throw new ArgumentException("Choose an existing non-root folder.");
        if (OperatingSystem.IsWindows() && folder.StartsWith(@"\\", StringComparison.Ordinal)) throw new ArgumentException("Network folders are unsupported.");
        for (DirectoryInfo? current = root; current is not null; current = current.Parent)
            if ((current.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Linked folders are unsupported.");
        var hits = new List<Evidence>();
        var skipped = new List<string>();
        int scanned = 0, total = 0;
        bool truncated = false;
        foreach (string path in Directory.EnumerateFiles(root.FullName))
        {
            token.ThrowIfCancellationRequested();
            if (!Extensions.Contains(Path.GetExtension(path))) continue;
            if (++total > FileLimit) { truncated = true; break; }
            string name = Path.GetFileName(path);
            try
            {
                var info = new FileInfo(path);
                if ((info.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System)) != 0 || info.Length > ByteLimit)
                { skipped.Add(name + ": linked, hidden, system or oversized"); continue; }
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                if (stream.Length > ByteLimit) { skipped.Add(name + ": oversized"); continue; }
                var bytes = new byte[checked((int)stream.Length)];
                stream.ReadExactly(bytes);
                if (stream.ReadByte() != -1) { skipped.Add(name + ": changed during read"); continue; }
                string text = StrictUtf8.GetString(bytes).TrimStart('\uFEFF');
                using var reader = new StringReader(text);
                int line = 0;
                while (reader.ReadLine() is { } value)
                {
                    token.ThrowIfCancellationRequested();
                    line++;
                    if (value.Contains(query, StringComparison.OrdinalIgnoreCase))
                    {
                        if (hits.Count < HitLimit)
                        {
                            int offset = value.IndexOf(query, StringComparison.OrdinalIgnoreCase);
                            int start = Math.Max(0, offset - 200);
                            string excerpt = (start > 0 ? "…" : "") + value.Substring(start, Math.Min(1000, value.Length - start)) + (value.Length - start > 1000 ? "…" : "");
                            hits.Add(new(name, line, excerpt));
                        }
                        else truncated = true;
                    }
                }
                scanned++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DecoderFallbackException)
            { skipped.Add(name + ": " + ex.Message); }
        }
        return new(hits.AsReadOnly(), skipped.AsReadOnly(), scanned, truncated);
    }
}
