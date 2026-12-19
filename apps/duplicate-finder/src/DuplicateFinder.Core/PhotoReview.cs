using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace DuplicateFinder.Core;

/// <summary>What could be read from one photo. Picture facts are null when the format could not be decoded.</summary>
public sealed record PhotoFacts(
    string Path, long Length,
    string? CaptureTime = null, string? SubSecond = null, string? Camera = null,
    int Width = 0, int Height = 0, ulong? Signature = null, string? ReadNote = null, VisualSignature? Visual = null)
{
    public bool HasPicture => Signature is not null && Width > 0 && Height > 0;
    public bool Unreadable => Length < 0;

    /// <summary>A file that could not be opened at all.</summary>
    public static PhotoFacts CannotRead(string path, string reason) => new(path, -1, ReadNote: reason);
    public bool IsRaw => PhotoReview.RawExtensions.Contains(System.IO.Path.GetExtension(Path));
}

public enum PhotoClass
{
    /// <summary>Byte-for-byte identical to an archive file (hash and full byte comparison).</summary>
    ExactCopy,
    /// <summary>Same capture (camera and capture instant) and same picture, re-saved or resized: an edit of an archived original.</summary>
    EditedCopy,
    /// <summary>Looks like an archived photo but a burst shot cannot be ruled out. Copied by default.</summary>
    PossibleEdit,
    /// <summary>Similar picture taken at a different moment: a distinct original. Copied by default.</summary>
    SimilarShot,
    /// <summary>RAW or JPEG partner of an archived photo: a distinct original. Copied by default.</summary>
    Companion,
    /// <summary>No match in the archive. Copied by default.</summary>
    Missing,
    /// <summary>Could not be read; neither compared nor copied.</summary>
    Unreadable,
}

public sealed record Review(string Incoming, PhotoClass Class, string? Match, string Reason, bool CopyByDefault);

/// <summary>
/// Compares an import with an archive without changing either. A file is left out of the copy plan only when it is
/// byte-identical to an archive file, or a high-confidence edit of one. Everything uncertain is copied, so a distinct
/// original is never left behind because it resembled something.
/// </summary>
public static class PhotoReview
{
    public static readonly IReadOnlySet<string> RawExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".dng", ".cr2", ".cr3", ".nef", ".arw", ".orf", ".rw2", ".raf" };

    /// <summary>Maximum differing bits (of 64) in the picture signature for two photos to count as the same picture.</summary>
    public const int SimilarBits = 10;

    public static int Distance(ulong a, ulong b) => BitOperations.PopCount(a ^ b);

    /// <summary>64-bit difference hash from a 9×8 greyscale thumbnail: each bit says whether a pixel is brighter than its right neighbour.</summary>
    public static ulong Signature(ReadOnlySpan<byte> grey9x8)
    {
        if (grey9x8.Length != 72) throw new ArgumentException("Expected 9×8 grey pixels.");
        ulong bits = 0;
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
                bits = (bits << 1) | (grey9x8[y * 9 + x] > grey9x8[y * 9 + x + 1] ? 1UL : 0UL);
        return bits;
    }

    private static bool SameAspect(PhotoFacts a, PhotoFacts b) =>
        Math.Abs((double)a.Width / a.Height - (double)b.Width / b.Height) <= 0.02 * Math.Max((double)a.Width / a.Height, 1);

    /// <param name="hash">SHA-256 of a file (called only for files whose sizes match).</param>
    /// <param name="sameBytes">Full byte comparison of two files.</param>
    public static IReadOnlyList<Review> Classify(IReadOnlyList<PhotoFacts> incoming, IReadOnlyList<PhotoFacts> archive,
        Func<string, string> hash, Func<string, string, bool> sameBytes, Func<string, string>? name = null, CancellationToken token = default)
    {
        name ??= System.IO.Path.GetFileName;
        var bySize = archive.Where(a => !a.Unreadable).GroupBy(a => a.Length).ToDictionary(g => g.Key, g => g.ToArray());
        var archiveHash = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string HashOf(string path) => archiveHash.TryGetValue(path, out var h) ? h : archiveHash[path] = hash(path);
        var byStem = archive.Where(a => !a.Unreadable).ToLookup(a => System.IO.Path.GetFileNameWithoutExtension(a.Path), StringComparer.OrdinalIgnoreCase);
        var pictures = archive.Where(a => a.HasPicture).ToArray();

        var reviews = new List<Review>();
        foreach (var item in incoming)
        {
            token.ThrowIfCancellationRequested();
            string file = name(item.Path);
            if (item.Unreadable) { reviews.Add(new(file, PhotoClass.Unreadable, null, item.ReadNote ?? "could not be read", false)); continue; }

            // 1. Exact copy: same size, same SHA-256, then every byte compared.
            if (bySize.TryGetValue(item.Length, out var sameSize))
            {
                string mine = hash(item.Path);
                var exact = sameSize.FirstOrDefault(a => HashOf(a.Path) == mine && sameBytes(item.Path, a.Path));
                if (exact is not null) { reviews.Add(new(file, PhotoClass.ExactCopy, name(exact.Path), "identical bytes (hash and full comparison)", false)); continue; }
            }

            // 2. RAW/JPEG partner: same file stem, one RAW and one not, and the same capture time where both have one.
            var partner = byStem[System.IO.Path.GetFileNameWithoutExtension(item.Path)]
                .FirstOrDefault(a => a.IsRaw != item.IsRaw && (a.CaptureTime is null || item.CaptureTime is null || a.CaptureTime == item.CaptureTime));
            if (partner is not null)
            {
                reviews.Add(new(file, PhotoClass.Companion, name(partner.Path),
                    item.IsRaw ? "RAW original of an archived photo; the archive does not have this RAW" : "processed partner of an archived RAW; a separate original", true));
                continue;
            }

            // 3. Same picture?
            PhotoFacts? best = null;
            int bestDistance = int.MaxValue;
            if (item.HasPicture)
                foreach (var a in pictures)
                {
                    if (!SameAspect(item, a)) continue;
                    int d = Distance(item.Signature!.Value, a.Signature!.Value);
                    if (d < bestDistance) { bestDistance = d; best = a; }
                }
            // 3b. The difference hash misses light crops. Only then, try the finer visual check (same aspect ratio).
            bool byVisual = false;
            if ((best is null || bestDistance > SimilarBits) && item.HasPicture && item.Visual is not null)
            {
                best = null;
                double closest = VisualSignature.Threshold;
                foreach (var a in pictures)
                {
                    if (a.Visual is null || !SameAspect(item, a)) continue;
                    double d = VisualSignature.Distance(item.Visual, a.Visual, closest);
                    if (d <= closest) { closest = d; best = a; byVisual = true; }
                }
                if (byVisual) bestDistance = 0;
            }
            if (best is null || bestDistance > SimilarBits)
            {
                reviews.Add(new(file, PhotoClass.Missing, null, item.HasPicture ? "no matching photo in the archive" : "no identical file in the archive; picture not compared (" + (item.ReadNote ?? "format not decoded") + ")", true));
                continue;
            }

            string match = name(best.Path);
            bool bothTimed = item.CaptureTime is not null && best.CaptureTime is not null;
            if (bothTimed && (item.CaptureTime != best.CaptureTime || item.Camera != best.Camera ||
                (item.SubSecond is not null && best.SubSecond is not null && item.SubSecond != best.SubSecond)))
            {
                reviews.Add(new(file, PhotoClass.SimilarShot, match, $"similar picture taken at a different moment ({item.CaptureTime}{Sub(item)} vs {best.CaptureTime}{Sub(best)}): a separate original", true));
            }
            else if (bothTimed && item.SubSecond is not null && best.SubSecond is not null)
            {
                reviews.Add(new(file, PhotoClass.EditedCopy, match, "same camera and capture instant (to the sub-second), same picture: an edited or re-saved copy", false));
            }
            else if (bothTimed && (item.Width != best.Width || item.Height != best.Height))
            {
                reviews.Add(new(file, PhotoClass.EditedCopy, match, $"same camera and capture time, same picture at a different size ({item.Width}×{item.Height} vs {best.Width}×{best.Height}): a resized copy", false));
            }
            else
            {
                reviews.Add(new(file, PhotoClass.PossibleEdit, match, bothTimed
                    ? "same picture and capture second, but a burst shot cannot be ruled out: copied to be safe"
                    : "same picture, but capture time is missing so a separate shot cannot be ruled out: copied to be safe", true));
            }
            if (byVisual) reviews[^1] = reviews[^1] with { Reason = reviews[^1].Reason + " (found by the finer picture check, for example a light crop)" };
        }
        return reviews;
    }

    private static string Sub(PhotoFacts f) => f.SubSecond is null ? "" : "." + f.SubSecond;
}

public sealed record CopyResult(string Source, string? Destination, string Sha256, string Result)
{
    public bool Copied => Result.StartsWith("copied", StringComparison.Ordinal);
    public bool AlreadyThere => Result.StartsWith("already", StringComparison.Ordinal);
    public bool Failed => Destination is null;
}

public sealed record CopyReport(IReadOnlyList<CopyResult> Results, string Manifest);

/// <summary>
/// Copies chosen import files into the archive. Each copy is written to a temporary file, read back and compared by
/// SHA-256 with what was read from the source, then renamed into place. Nothing is overwritten or deleted; the import
/// folder is only read. A manifest of every copy is written next to the copies.
/// </summary>
public static class CopyPlan
{
    public static CopyReport Execute(IReadOnlyList<(string Source, PhotoClass Class)> items, string destinationFolder, CancellationToken token = default)
    {
        Directory.CreateDirectory(destinationFolder);
        var results = new List<CopyResult>();
        foreach (var (source, kind) in items)
        {
            token.ThrowIfCancellationRequested();
            string partial = Path.Combine(destinationFolder, "." + Guid.NewGuid().ToString("N") + ".partial");
            try
            {
                string sourceHash;
                using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var output = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
                {
                    var buffer = new byte[256 * 1024];
                    int read;
                    while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        token.ThrowIfCancellationRequested();
                        hasher.AppendData(buffer, 0, read);
                        output.Write(buffer, 0, read);
                    }
                    output.Flush(flushToDisk: true);
                    sourceHash = Convert.ToHexStringLower(hasher.GetHashAndReset());
                }
                string written;
                using (var check = new FileStream(partial, FileMode.Open, FileAccess.Read, FileShare.None))
                    written = Convert.ToHexStringLower(SHA256.HashData(check));
                if (written != sourceHash) { results.Add(new(source, null, sourceHash, "FAILED: copy did not read back identically")); continue; }
                string? already = SameNamedCopy(destinationFolder, Path.GetFileName(source), sourceHash, new FileInfo(partial).Length);
                if (already is not null) { results.Add(new(source, already, sourceHash, "already in destination (identical); not copied again")); continue; }
                File.SetLastWriteTimeUtc(partial, File.GetLastWriteTimeUtc(source));
                string destination = FreeName(destinationFolder, Path.GetFileName(source));
                File.Move(partial, destination, overwrite: false);
                results.Add(new(source, destination, sourceHash, "copied and verified (" + kind + ")"));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                results.Add(new(source, null, "", "FAILED: " + ex.Message));
            }
            finally
            {
                if (File.Exists(partial)) File.Delete(partial);
            }
        }
        return new(results, WriteManifest(destinationFolder, results));
    }

    /// <summary>An existing file with this name (or a numbered variant) that already holds exactly these bytes.</summary>
    private static string? SameNamedCopy(string folder, string fileName, string sha256, long length)
    {
        string stem = Path.GetFileNameWithoutExtension(fileName), extension = Path.GetExtension(fileName);
        for (int i = 1; ; i++)
        {
            string candidate = Path.Combine(folder, i == 1 ? fileName : string.Create(CultureInfo.InvariantCulture, $"{stem} ({i}){extension}"));
            if (!File.Exists(candidate)) return null;
            if (new FileInfo(candidate).Length != length) continue;
            using var stream = new FileStream(candidate, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (Convert.ToHexStringLower(SHA256.HashData(stream)) == sha256) return candidate;
        }
    }

    private static string FreeName(string folder, string fileName)
    {
        string stem = Path.GetFileNameWithoutExtension(fileName), extension = Path.GetExtension(fileName);
        string candidate = Path.Combine(folder, fileName);
        for (int i = 2; File.Exists(candidate) || Directory.Exists(candidate); i++)
            candidate = Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"{stem} ({i}){extension}"));
        return candidate;
    }

    private static string WriteManifest(string folder, IReadOnlyList<CopyResult> results)
    {
        var csv = new StringBuilder("source,destination,sha256,result\r\n");
        foreach (var r in results) csv.Append(Cell(r.Source)).Append(',').Append(Cell(r.Destination ?? "")).Append(',').Append(r.Sha256).Append(',').Append(Cell(r.Result)).Append("\r\n");
        string path = FreeName(folder, "import-manifest.csv");
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        stream.Write(Encoding.UTF8.GetPreamble());
        stream.Write(Encoding.UTF8.GetBytes(csv.ToString()));
        return path;
    }

    private static string Cell(string value)
    {
        string v = value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + value : value;
        return v.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? "\"" + v.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : v;
    }
}
