using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ScreenClip.Core;

/// <summary>A solid mask in frame pixels.</summary>
public readonly record struct MaskRect(int X, int Y, int Width, int Height)
{
    /// <summary>Parses "x,y,width,height" (invariant integers) so masks can be entered without a pointer.</summary>
    public static MaskRect Parse(string text)
    {
        var parts = text.Split(',', StringSplitOptions.TrimEntries);
        if (parts.Length != 4 || !parts.All(p => int.TryParse(p, NumberStyles.Integer, CultureInfo.InvariantCulture, out _)))
            throw new FormatException("Enter a mask as x,y,width,height, for example 40,120,300,24.");
        var v = parts.Select(p => int.Parse(p, CultureInfo.InvariantCulture)).ToArray();
        if (v[0] < 0 || v[1] < 0 || v[2] <= 0 || v[3] <= 0) throw new FormatException("Mask position must be 0 or more and its size more than 0.");
        return new(v[0], v[1], v[2], v[3]);
    }

    public override string ToString() => FormattableString.Invariant($"{X},{Y},{Width},{Height}");

    /// <summary>
    /// Turns a box drawn on the preview (shown at <paramref name="shownWidth"/>×<paramref name="shownHeight"/>) into a mask
    /// in picture pixels. Each axis uses its own scale and edges round outward, so the mask never covers less than the box;
    /// the result is clipped to the picture. Returns null for a click or a box under 2 picture pixels.
    /// </summary>
    public static MaskRect? FromPreviewBox(double left, double top, double width, double height, double shownWidth, double shownHeight, int pictureWidth, int pictureHeight)
    {
        if (!(shownWidth > 0 && shownHeight > 0 && pictureWidth > 0 && pictureHeight > 0) || !double.IsFinite(left + top + width + height)) return null;
        double sx = pictureWidth / shownWidth, sy = pictureHeight / shownHeight;
        double x0 = Math.Min(left, left + width), x1 = Math.Max(left, left + width);
        double y0 = Math.Min(top, top + height), y1 = Math.Max(top, top + height);
        int x = (int)Math.Clamp(Math.Floor(x0 * sx), 0, pictureWidth), y = (int)Math.Clamp(Math.Floor(y0 * sy), 0, pictureHeight);
        int right = (int)Math.Clamp(Math.Ceiling(x1 * sx), 0, pictureWidth), bottom = (int)Math.Clamp(Math.Ceiling(y1 * sy), 0, pictureHeight);
        return right - x < 2 || bottom - y < 2 ? null : new MaskRect(x, y, right - x, bottom - y);
    }

    /// <summary>The part of this mask inside a w×h frame, or null if none of it is.</summary>
    public MaskRect? Within(int width, int height)
    {
        int x0 = Math.Clamp(X, 0, width), y0 = Math.Clamp(Y, 0, height);
        int x1 = (int)Math.Clamp((long)X + Width, 0, width), y1 = (int)Math.Clamp((long)Y + Height, 0, height);
        return x1 > x0 && y1 > y0 ? new MaskRect(x0, y0, x1 - x0, y1 - y0) : null;
    }
}

public static class Redaction
{
    /// <summary>Returns a copy with every mask filled opaque black. Masks entirely outside the frame are refused.</summary>
    public static byte[] Apply(ReadOnlySpan<byte> bgra, int width, int height, IEnumerable<MaskRect> masks)
    {
        if (bgra.Length != width * height * 4) throw new ArgumentException("Pixel buffer does not match the frame size.");
        var output = bgra.ToArray();
        foreach (var mask in masks)
        {
            var m = mask.Within(width, height) ?? throw new ArgumentException($"Mask {mask} is outside the {width}×{height} frame.");
            for (int y = m.Y; y < m.Y + m.Height; y++)
            {
                var row = output.AsSpan((y * width + m.X) * 4, m.Width * 4);
                for (int i = 0; i < row.Length; i += 4) { row[i] = 0; row[i + 1] = 0; row[i + 2] = 0; row[i + 3] = 255; }
            }
        }
        return output;
    }

    /// <summary>Counts pixels inside the masks that are not pure black.</summary>
    public static int Leaks(ReadOnlySpan<byte> bgra, int width, int height, IEnumerable<MaskRect> masks)
    {
        int leaks = 0;
        foreach (var mask in masks)
        {
            if (mask.Within(width, height) is not { } m) continue;
            for (int y = m.Y; y < m.Y + m.Height; y++)
                for (int x = m.X; x < m.X + m.Width; x++)
                {
                    int o = (y * width + x) * 4;
                    if (bgra[o] != 0 || bgra[o + 1] != 0 || bgra[o + 2] != 0) leaks++;
                }
        }
        return leaks;
    }
}

public static class Frames
{
    /// <summary>True when every pixel has the same colour: what a failed capture usually looks like.</summary>
    public static bool LooksBlank(ReadOnlySpan<byte> bgra)
    {
        if (bgra.Length < 4) return true;
        for (int i = 4; i < bgra.Length; i += 4)
            if (bgra[i] != bgra[0] || bgra[i + 1] != bgra[1] || bgra[i + 2] != bgra[2]) return false;
        return true;
    }
}

/// <summary>One reproduction step: the caption the user wrote and the frame they captured, with its masks.</summary>
public sealed record CapsuleStep(string Caption, byte[] Bgra, int Width, int Height, IReadOnlyList<MaskRect> Masks);

/// <summary>Environment values the user chose to include. Nothing is collected automatically.</summary>
public sealed record CapsuleEnvironment(string? AppName = null, string? AppVersion = null, string? WindowsVersion = null);

/// <summary>
/// Values that must never appear in an exported bundle's text (for example the Windows user name, the computer name or
/// the profile path). Shorter than 3 characters are not checked because they would match ordinary words.
/// </summary>
public sealed record PrivacyTerms(IReadOnlyList<(string Label, string Value)> Terms)
{
    public IEnumerable<(string Label, string Value)> Checked => Terms.Where(t => t.Value.Trim().Length >= 3);
}

public static class CapsuleBundle
{
    public const string Schema = "windows-foundry/bug-capsule@1";
    public const int MaxSteps = 50;
    private static readonly DateTimeOffset FixedTime = new(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static string StepFile(int index) => FormattableString.Invariant($"steps/step-{index + 1:00}.png");

    /// <summary>Text fields of the bundle that contain a privacy term, before anything is written.</summary>
    public static IReadOnlyList<string> PrivacyFindings(Report report, IReadOnlyList<CapsuleStep> steps, CapsuleEnvironment environment, PrivacyTerms privacy)
    {
        var fields = new List<(string Name, string? Text)>
        {
            ("Title", report.Title), ("Steps", report.Steps), ("Expected behavior", report.Expected), ("Actual behavior", report.Actual), ("Environment", report.Environment),
            ("App name", environment.AppName), ("App version", environment.AppVersion), ("Windows version", environment.WindowsVersion),
        };
        for (int i = 0; i < steps.Count; i++) fields.Add(($"Step {i + 1} caption", steps[i].Caption));
        return [.. from f in fields
                   from t in privacy.Checked
                   where f.Text is not null && f.Text.Contains(t.Value.Trim(), StringComparison.OrdinalIgnoreCase)
                   select $"{f.Name} contains your {t.Label}."];
    }

    /// <summary>
    /// Writes the bundle to a new file and verifies it by reading it back. Returns the problems found; when any are found
    /// the file is not left behind. Masks are burnt into the pixels before encoding, so no unmasked copy is written.
    /// </summary>
    public static IReadOnlyList<string> Write(string path, Report report, IReadOnlyList<CapsuleStep> steps, CapsuleEnvironment environment, PrivacyTerms privacy)
    {
        if (steps.Count is 0 or > MaxSteps) throw new ArgumentException($"Add between 1 and {MaxSteps} captured steps.");
        var findings = PrivacyFindings(report, steps, environment, privacy);
        if (findings.Count > 0) return findings;

        var redacted = steps.Select(s => Redaction.Apply(s.Bgra, s.Width, s.Height, s.Masks)).ToArray();
        string markdown = Markdown(report, steps, environment);
        byte[] metadata = Metadata(steps, redacted, environment);

        string directory = Path.GetDirectoryName(Path.GetFullPath(path)) ?? throw new ArgumentException("Choose a folder for the bundle.");
        string temp = Path.Combine(directory, "." + Path.GetFileName(path) + "." + Guid.NewGuid().ToString("N") + ".partial");
        try
        {
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var zip = new ZipArchive(file, ZipArchiveMode.Create))
            {
                Add(zip, "report.md", Encoding.UTF8.GetBytes(markdown));
                for (int i = 0; i < steps.Count; i++) Add(zip, StepFile(i), Png.Encode(redacted[i], steps[i].Width, steps[i].Height));
                Add(zip, "metadata.json", metadata);
            }
            var problems = Verify(temp, steps, privacy);
            if (problems.Count > 0) return problems;
            File.Move(temp, path, overwrite: false);
            return [];
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    /// <summary>
    /// Independent check of a written bundle: exact entry set, PNG chunks limited to IHDR/IDAT/IEND, decoded pixels equal
    /// to the reviewed (masked) frames, no non-black pixel under any mask, and no privacy term in the text entries.
    /// </summary>
    public static IReadOnlyList<string> Verify(string path, IReadOnlyList<CapsuleStep> steps, PrivacyTerms privacy)
    {
        var problems = new List<string>();
        using var zip = ZipFile.OpenRead(path);
        var expected = new[] { "report.md", "metadata.json" }.Concat(steps.Select((_, i) => StepFile(i))).Order(StringComparer.Ordinal).ToArray();
        var actual = zip.Entries.Select(e => e.FullName).Order(StringComparer.Ordinal).ToArray();
        if (!expected.SequenceEqual(actual)) problems.Add("The bundle's files are not exactly report.md, metadata.json and one picture per step.");

        var needles = privacy.Checked.SelectMany(t => new[] { (t.Label, Bytes: Encoding.UTF8.GetBytes(t.Value.Trim())), (t.Label, Bytes: Encoding.Unicode.GetBytes(t.Value.Trim())) }).ToArray();
        foreach (var entry in zip.Entries)
        {
            using var stream = entry.Open();
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            byte[] bytes = buffer.ToArray();
            // Text entries only: compressed picture bytes would match short terms by chance. Pixels showing a name are
            // the user's to mask; the app says so before export.
            if (!entry.FullName.StartsWith("steps/", StringComparison.Ordinal))
            {
                foreach (var (label, needle) in needles)
                    if (ContainsIgnoreAsciiCase(bytes, needle)) problems.Add($"{entry.FullName} contains your {label}.");
                continue;
            }
            int step = int.Parse(entry.FullName.AsSpan(11, 2), CultureInfo.InvariantCulture) - 1;
            if (step < 0 || step >= steps.Count) continue;
            var s = steps[step];
            PngImage image;
            try { image = Png.Decode(bytes); }
            catch (InvalidDataException ex) { problems.Add($"{entry.FullName} cannot be read back: {ex.Message}"); continue; }
            if (image.Chunks.Any(c => c is not ("IHDR" or "IDAT" or "IEND"))) problems.Add($"{entry.FullName} contains extra data chunks.");
            if (image.Width != s.Width || image.Height != s.Height) { problems.Add($"{entry.FullName} has the wrong size."); continue; }
            int leaks = Redaction.Leaks(image.Bgra, image.Width, image.Height, s.Masks);
            if (leaks > 0) problems.Add($"{entry.FullName}: {leaks} pixels under masks are not black.");
            var reviewed = Redaction.Apply(s.Bgra, s.Width, s.Height, s.Masks);
            if (!SHA256.HashData(reviewed).AsSpan().SequenceEqual(SHA256.HashData(image.Bgra))) problems.Add($"{entry.FullName} does not match the reviewed frame.");
        }
        return problems;
    }

    private static string Markdown(Report report, IReadOnlyList<CapsuleStep> steps, CapsuleEnvironment environment)
    {
        var text = new StringBuilder(BugReport.Markdown(report));
        text.Append("## Captured steps\n\n");
        for (int i = 0; i < steps.Count; i++)
        {
            text.Append(CultureInfo.InvariantCulture, $"{i + 1}. ![Step {i + 1}]({StepFile(i)})");
            if (steps[i].Masks.Count > 0) text.Append(CultureInfo.InvariantCulture, $" ({steps[i].Masks.Count} masked region{(steps[i].Masks.Count == 1 ? "" : "s")})");
            text.Append("\n\n");
            foreach (var line in Clean(steps[i].Caption, $"Step {i + 1} caption").Split('\n')) text.Append("        ").Append(line).Append('\n');
            text.Append('\n');
        }
        var chosen = new[] { ("Application", environment.AppName), ("Application version", environment.AppVersion), ("Windows version", environment.WindowsVersion) }
            .Where(e => !string.IsNullOrWhiteSpace(e.Item2)).ToArray();
        if (chosen.Length > 0)
        {
            text.Append("## Selected environment\n\n");
            foreach (var (name, value) in chosen) text.Append("    ").Append(name).Append(": ").Append(Clean(value!, name).Replace('\n', ' ')).Append('\n');
            text.Append('\n');
        }
        return text.ToString();
    }

    private static byte[] Metadata(IReadOnlyList<CapsuleStep> steps, byte[][] redacted, CapsuleEnvironment environment)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
        {
            json.WriteStartObject();
            json.WriteString("schema", Schema);
            json.WriteStartArray("steps");
            for (int i = 0; i < steps.Count; i++)
            {
                json.WriteStartObject();
                json.WriteString("file", StepFile(i));
                json.WriteString("caption", steps[i].Caption.Trim());
                json.WriteNumber("width", steps[i].Width);
                json.WriteNumber("height", steps[i].Height);
                json.WriteString("pixelsSha256", Convert.ToHexStringLower(SHA256.HashData(redacted[i])));
                json.WriteStartArray("masks");
                foreach (var m in steps[i].Masks) json.WriteStringValue(m.ToString());
                json.WriteEndArray();
                json.WriteEndObject();
            }
            json.WriteEndArray();
            json.WriteStartObject("environment");
            if (!string.IsNullOrWhiteSpace(environment.AppName)) json.WriteString("app", environment.AppName.Trim());
            if (!string.IsNullOrWhiteSpace(environment.AppVersion)) json.WriteString("appVersion", environment.AppVersion.Trim());
            if (!string.IsNullOrWhiteSpace(environment.WindowsVersion)) json.WriteString("windowsVersion", environment.WindowsVersion.Trim());
            json.WriteEndObject();
            json.WriteEndObject();
        }
        return buffer.ToArray();
    }

    private static string Clean(string value, string label)
    {
        string text = value.Trim();
        if (text.Length == 0) throw new ArgumentException(label + " is required.");
        if (text.Length > 2000) throw new ArgumentException(label + " is too long.");
        if (text.Any(c => char.IsControl(c) && c is not '\r' and not '\n' and not '\t')) throw new ArgumentException(label + " contains unsupported control characters.");
        return text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
    }

    private static void Add(ZipArchive zip, string name, byte[] bytes)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        entry.LastWriteTime = FixedTime; // no local time or time zone in the bundle
        using var stream = entry.Open();
        stream.Write(bytes);
    }

    private static bool ContainsIgnoreAsciiCase(ReadOnlySpan<byte> haystack, ReadOnlySpan<byte> needle)
    {
        if (needle.Length == 0) return false;
        for (int i = 0; i + needle.Length <= haystack.Length; i++)
        {
            int j = 0;
            while (j < needle.Length && Lower(haystack[i + j]) == Lower(needle[j])) j++;
            if (j == needle.Length) return true;
        }
        return false;
        static byte Lower(byte b) => b is >= (byte)'A' and <= (byte)'Z' ? (byte)(b + 32) : b;
    }
}
