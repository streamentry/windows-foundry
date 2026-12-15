using System.Text;

namespace LocalSearch.Core;

/// <summary>Reads the pages of one document as lines of text (for example local OCR). Throws IOException when it cannot.</summary>
public delegate IReadOnlyList<IReadOnlyList<string>> PageReader(string path, CancellationToken token);

public sealed record PageLine(int Page, int Line, string Text);

/// <summary>One document as last read. <see cref="Failure"/> is set when it could not be read; its lines are then empty.</summary>
public sealed record IndexedFile(string RelativePath, long Length, long WriteTicks, int Pages, IReadOnlyList<PageLine> Lines, string? Failure);

public sealed record PageHit(string File, int Page, int Line, string Text, MatchKind Kind);

public sealed record IndexCoverage(int Files, int Pages, int Read, int Reused, int Removed, IReadOnlyList<string> Failed, IReadOnlyList<string> Skipped, bool Complete);

public sealed record PageSearchResult(IReadOnlyList<PageHit> Hits, bool Truncated);

/// <summary>
/// A local, per-folder index of document text by page and line. Only documents that are new or whose
/// size or modified time changed are read again; documents that could not be read stay listed with the
/// reason, and an interrupted update is reported as incomplete rather than presented as full coverage.
/// </summary>
public sealed class DocumentIndex
{
    public const int MaxFiles = 5000;
    public const int MaxHits = 300;
    private const int TextByteLimit = 2 * 1024 * 1024;
    private const string Header = "DOCUMENT-FINDER-INDEX 1";
    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase) { ".txt", ".md", ".csv", ".log" };
    private static readonly HashSet<string> ScanExtensions = new(StringComparer.OrdinalIgnoreCase) { ".pdf", ".png", ".jpg", ".jpeg", ".tif", ".tiff", ".bmp" };
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private const FileAttributes Excluded = FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System;

    private static readonly IFormatProvider Inv = System.Globalization.CultureInfo.InvariantCulture;
    private readonly Dictionary<string, IndexedFile> files = new(StringComparer.OrdinalIgnoreCase);

    public string Root { get; }
    public IReadOnlyCollection<IndexedFile> Files => files.Values;

    private DocumentIndex(string root) => Root = root;

    public static bool IsSupported(string path) => TextExtensions.Contains(Path.GetExtension(path)) || ScanExtensions.Contains(Path.GetExtension(path));

    /// <summary>Validates <paramref name="folder"/> and returns an empty index for it.</summary>
    public static DocumentIndex For(string folder)
    {
        if (!Path.IsPathFullyQualified(folder)) throw new ArgumentException("Enter a complete folder path.");
        if (OperatingSystem.IsWindows() && folder.StartsWith(@"\\", StringComparison.Ordinal)) throw new ArgumentException("Network folders are unsupported.");
        var root = new DirectoryInfo(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)));
        if (!root.Exists || root.Parent is null) throw new ArgumentException("Choose an existing non-root folder.");
        for (DirectoryInfo? current = root; current is not null; current = current.Parent)
            if ((current.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Linked folders are unsupported.");
        return new DocumentIndex(root.FullName);
    }

    /// <summary>
    /// Brings the index up to date with the folder. <paramref name="scans"/> reads PDFs and images; without it those
    /// documents are listed as failed. On cancellation the work done so far is kept (call <see cref="Save"/>) and the
    /// exception propagates.
    /// </summary>
    public IndexCoverage Update(PageReader? scans, IProgress<string>? progress = null, CancellationToken token = default)
    {
        var skipped = new List<string>();
        var present = Walk(skipped, token);
        int removed = 0;
        foreach (string gone in files.Keys.Where(k => !present.ContainsKey(k)).ToArray()) { files.Remove(gone); removed++; }

        int read = 0, reused = 0, n = 0;
        foreach (var (relative, info) in present.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
        {
            token.ThrowIfCancellationRequested();
            n++;
            long ticks = info.LastWriteTimeUtc.Ticks;
            // Unchanged documents are reused; documents that failed before are tried again, since failures can be temporary.
            if (files.TryGetValue(relative, out var known) && known.Failure is null && known.Length == info.Length && known.WriteTicks == ticks) { reused++; continue; }
            progress?.Report($"Reading {n} of {present.Count}: {relative}");
            files[relative] = Read(relative, info, scans, token);
            read++;
        }
        return Coverage(read, reused, removed, skipped, complete: true);
    }

    public IndexCoverage Coverage(int read = 0, int reused = 0, int removed = 0, IReadOnlyList<string>? skipped = null, bool complete = false) => new(
        files.Count,
        files.Values.Sum(f => f.Pages),
        read, reused, removed,
        files.Values.Where(f => f.Failure is not null).OrderBy(f => f.RelativePath, StringComparer.OrdinalIgnoreCase).Select(f => f.RelativePath + ": " + f.Failure).ToArray(),
        skipped ?? [],
        complete);

    /// <summary>Hits ordered by match quality, then file, page and line.</summary>
    public PageSearchResult Search(string query, CancellationToken token = default)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Length > 256) throw new ArgumentException("Enter a search term of 1–256 characters.");
        var hits = new List<PageHit>();
        bool consensus = IdMatcher.Key(query).Length >= IdMatcher.MinConsensusKey;
        foreach (var file in files.Values)
        {
            // Per page: readings one character off the ID. Kept only for pages with no direct match.
            var near = new Dictionary<int, List<(PageLine Line, NearReading Reading)>>();
            var matchedPages = new HashSet<int>();
            foreach (var line in file.Lines)
            {
                token.ThrowIfCancellationRequested();
                if (IdMatcher.Find(line.Text, query) is { } m)
                {
                    hits.Add(new(file.RelativePath, line.Page, line.Line, Excerpt(line.Text, m), m.Kind));
                    matchedPages.Add(line.Page);
                }
                else if (consensus && IdMatcher.FindNear(line.Text, query) is { } n)
                {
                    if (!near.TryGetValue(line.Page, out var list)) near[line.Page] = list = [];
                    list.Add((line, n));
                }
            }
            foreach (var (page, readings) in near)
            {
                // Two or more readings, wrong in different places, together confirm every character.
                if (matchedPages.Contains(page) || readings.Select(r => r.Reading.Offset).Distinct().Count() < 2) continue;
                var (first, reading) = readings[0];
                hits.Add(new(file.RelativePath, page, first.Line, Excerpt(first.Text, new IdMatch(MatchKind.PageConsensus, reading.Start, reading.Length)), MatchKind.PageConsensus));
            }
        }
        var ordered = hits.OrderBy(h => h.Kind).ThenBy(h => h.File, StringComparer.OrdinalIgnoreCase).ThenBy(h => h.Page).ThenBy(h => h.Line).ToList();
        bool truncated = ordered.Count > MaxHits;
        return new(ordered.Take(MaxHits).ToArray(), truncated);
    }

    private static string Excerpt(string text, IdMatch m)
    {
        int start = Math.Max(0, m.Start - 160);
        int length = Math.Min(text.Length - start, 480);
        return (start > 0 ? "…" : "") + text.Substring(start, length) + (start + length < text.Length ? "…" : "");
    }

    private Dictionary<string, FileInfo> Walk(List<string> skipped, CancellationToken token)
    {
        var found = new Dictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase);
        var pending = new Stack<string>();
        pending.Push(Root);
        while (pending.Count > 0)
        {
            token.ThrowIfCancellationRequested();
            string dir = pending.Pop();
            string[] entries, subdirs;
            try { entries = Directory.GetFiles(dir); subdirs = Directory.GetDirectories(dir); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { skipped.Add($"Folder not read: {Path.GetRelativePath(Root, dir)} — {ex.Message}"); continue; }
            foreach (string path in entries)
            {
                if (!IsSupported(path)) continue;
                var info = new FileInfo(path);
                if ((info.Attributes & Excluded) != 0) { skipped.Add($"Hidden, system or linked file: {Path.GetRelativePath(Root, path)}"); continue; }
                if (found.Count == MaxFiles) throw new ArgumentException($"Choose a folder with at most {MaxFiles:N0} supported documents.");
                found[Path.GetRelativePath(Root, path)] = info;
            }
            foreach (string sub in subdirs)
            {
                FileAttributes attributes;
                try { attributes = File.GetAttributes(sub); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                { skipped.Add($"Folder not read: {Path.GetRelativePath(Root, sub)} — {ex.Message}"); continue; }
                if ((attributes & Excluded) != 0) skipped.Add($"Hidden, system or linked folder: {Path.GetRelativePath(Root, sub)}");
                else pending.Push(sub);
            }
        }
        return found;
    }

    private static IndexedFile Read(string relative, FileInfo info, PageReader? scans, CancellationToken token)
    {
        long ticks = info.LastWriteTimeUtc.Ticks;
        try
        {
            IReadOnlyList<IReadOnlyList<string>> pages;
            if (TextExtensions.Contains(info.Extension))
            {
                if (info.Length > TextByteLimit) return new(relative, info.Length, ticks, 0, [], "larger than 2 MB");
                string text = StrictUtf8.GetString(File.ReadAllBytes(info.FullName)).TrimStart('\uFEFF');
                pages = [text.Split(["\r\n", "\n", "\r"], StringSplitOptions.None)];
            }
            else if (scans is null) return new(relative, info.Length, ticks, 0, [], "PDF and image reading is not available");
            else pages = scans(info.FullName, token);

            var lines = new List<PageLine>();
            for (int p = 0; p < pages.Count; p++)
                for (int l = 0; l < pages[p].Count; l++)
                    if (!string.IsNullOrWhiteSpace(pages[p][l])) lines.Add(new(p + 1, l + 1, pages[p][l]));
            info.Refresh();
            if (!info.Exists || info.LastWriteTimeUtc.Ticks != ticks) return new(relative, info.Length, ticks, 0, [], "changed while being read");
            string? note = pages.Count > 0 && lines.Count == 0 ? "no text found" : null;
            return new(relative, info.Length, ticks, pages.Count, lines.AsReadOnly(), note);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DecoderFallbackException)
        {
            return new(relative, info.Length, ticks, 0, [], ex is DecoderFallbackException ? "not valid UTF-8 text" : ex.Message);
        }
    }

    // ---- storage: a plain local text file, written atomically ----

    public void Save(string storePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(storePath)!);
        var sb = new StringBuilder().Append(Header).Append('\n').Append("R\t").Append(Escape(Root)).Append('\n');
        foreach (var f in files.Values.OrderBy(f => f.RelativePath, StringComparer.OrdinalIgnoreCase))
        {
            sb.Append("F\t").Append(Escape(f.RelativePath)).Append('\t').Append(f.Length).Append('\t').Append(f.WriteTicks)
              .Append('\t').Append(f.Pages).Append('\t').Append(Escape(f.Failure ?? "")).Append('\n');
            foreach (var l in f.Lines) sb.Append("L\t").Append(l.Page).Append('\t').Append(l.Line).Append('\t').Append(Escape(l.Text)).Append('\n');
        }
        string temp = storePath + ".tmp";
        File.WriteAllText(temp, sb.ToString(), new UTF8Encoding(false));
        File.Move(temp, storePath, overwrite: true);
    }

    /// <summary>Loads a saved index for <paramref name="folder"/>. A missing, damaged or other-folder file yields an empty index.</summary>
    public static DocumentIndex Load(string folder, string storePath)
    {
        var index = For(folder);
        if (!File.Exists(storePath)) return index;
        try
        {
            using var reader = new StreamReader(storePath, StrictUtf8);
            if (reader.ReadLine() != Header) return index;
            string? rootLine = reader.ReadLine();
            if (rootLine is null || !rootLine.StartsWith("R\t", StringComparison.Ordinal) || !string.Equals(Unescape(rootLine[2..]), index.Root, StringComparison.OrdinalIgnoreCase)) return index;
            string? name = null; long length = 0, ticks = 0; int pages = 0; string? failure = null; List<PageLine>? lines = null;
            void Flush() { if (name is not null) index.files[name] = new(name, length, ticks, pages, lines!.AsReadOnly(), failure); }
            while (reader.ReadLine() is { } row)
            {
                string[] p = row.Split('\t');
                if (p[0] == "F" && p.Length == 6)
                {
                    Flush();
                    name = Unescape(p[1]); length = long.Parse(p[2], Inv); ticks = long.Parse(p[3], Inv); pages = int.Parse(p[4], Inv);
                    failure = p[5].Length == 0 ? null : Unescape(p[5]); lines = [];
                }
                else if (p[0] == "L" && p.Length == 4 && lines is not null) lines.Add(new(int.Parse(p[1], Inv), int.Parse(p[2], Inv), Unescape(p[3])));
                else throw new FormatException("Unexpected index line.");
            }
            Flush();
            return index;
        }
        catch (Exception ex) when (ex is FormatException or OverflowException or DecoderFallbackException or IOException)
        {
            return For(folder);
        }
    }

    private static string Escape(string s) => s.Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\n", "\\n").Replace("\r", "\\r");

    private static string Unescape(string s)
    {
        var sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] != '\\' || i + 1 == s.Length) { sb.Append(s[i]); continue; }
            sb.Append(s[++i] switch { 't' => '\t', 'n' => '\n', 'r' => '\r', _ => s[i] });
        }
        return sb.ToString();
    }
}
