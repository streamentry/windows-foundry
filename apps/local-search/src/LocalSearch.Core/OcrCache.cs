using System.Text.Json;

namespace LocalSearch.Core;

/// <summary>
/// Keeps OCR results on this PC, keyed by the file's SHA-256 and the OCR language, so a document is read once and a
/// changed document is never answered from old text. Only fully read documents are stored; failed pages are retried.
/// The cache holds document text, so it lives under the user's local app data and can be cleared.
/// </summary>
public sealed class OcrCache(string directory)
{
    private const string Format = "windows-foundry/ocr-cache@1";
    public string Directory { get; } = directory;

    private string PathFor(string sha256, string engine) => Path.Combine(Directory, $"{sha256}.{Sanitize(engine)}.json");

    private static string Sanitize(string value) => new([.. value.Select(c => char.IsAsciiLetterOrDigit(c) || c == '-' ? c : '_')]);

    public IReadOnlyList<PageText>? Load(string sha256, string engine)
    {
        string path = PathFor(sha256, engine);
        if (!File.Exists(path)) return null;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
            var root = doc.RootElement;
            if (root.GetProperty("format").GetString() != Format || root.GetProperty("sha256").GetString() != sha256) return null;
            return [.. root.GetProperty("pages").EnumerateArray().Select(p => new PageText(
                p.GetProperty("page").GetInt32(), p.GetProperty("width").GetDouble(), p.GetProperty("height").GetDouble(),
                [.. p.GetProperty("lines").EnumerateArray().Select(l => new OcrLine(
                    [.. l.EnumerateArray().Select(w => new OcrWord(w[0].GetString()!, w[1].GetDouble(), w[2].GetDouble(), w[3].GetDouble(), w[4].GetDouble()))]))]))];
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or IOException or IndexOutOfRangeException)
        {
            return null; // unreadable cache entry: read the document again
        }
    }

    public void Save(string sha256, string engine, IReadOnlyList<PageText> pages)
    {
        System.IO.Directory.CreateDirectory(Directory);
        string path = PathFor(sha256, engine), temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        using (var json = new Utf8JsonWriter(stream))
        {
            json.WriteStartObject();
            json.WriteString("format", Format);
            json.WriteString("sha256", sha256);
            json.WriteString("engine", engine);
            json.WriteStartArray("pages");
            foreach (var page in pages)
            {
                json.WriteStartObject();
                json.WriteNumber("page", page.Page);
                json.WriteNumber("width", page.Width);
                json.WriteNumber("height", page.Height);
                json.WriteStartArray("lines");
                foreach (var line in page.Lines)
                {
                    json.WriteStartArray();
                    foreach (var w in line.Words)
                    {
                        json.WriteStartArray();
                        json.WriteStringValue(w.Text);
                        json.WriteNumberValue(w.X); json.WriteNumberValue(w.Y); json.WriteNumberValue(w.Width); json.WriteNumberValue(w.Height);
                        json.WriteEndArray();
                    }
                    json.WriteEndArray();
                }
                json.WriteEndArray();
                json.WriteEndObject();
            }
            json.WriteEndArray();
            json.WriteEndObject();
        }
        File.Move(temp, path, overwrite: true);
    }

    /// <summary>Deletes every cached result. Returns how many entries were removed.</summary>
    public int Clear()
    {
        if (!System.IO.Directory.Exists(Directory)) return 0;
        int removed = 0;
        foreach (var file in System.IO.Directory.EnumerateFiles(Directory, "*.json")) { File.Delete(file); removed++; }
        return removed;
    }
}
