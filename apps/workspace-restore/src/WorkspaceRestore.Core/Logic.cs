using System.Text.Json;

namespace WorkspaceRestore.Core;

public sealed record Checkpoint(string Title, string NextAction, IReadOnlyList<string> Resources);
public sealed record ResourceState(string Resource, string State, string Kind);

public static class ProjectCheckpoint
{
    private const int MaxBytes = 256_000;
    /// <summary>Splits typed or pasted text into lines. WinUI text boxes separate lines with a lone carriage return.</summary>
    public static string[] SplitLines(string text) => text.Split(['\r', '\n'], StringSplitOptions.None);
    public static Checkpoint Create(string title, string next, IEnumerable<string> resources)
    {
        title = title.Trim(); next = next.Trim();
        if (title.Length is < 1 or > 100 || next.Length > 4000 || title.Any(char.IsControl))
            throw new ArgumentException("Use a title of 1–100 characters and next action of at most 4,000 characters.");
        var list = resources.Select(s => s.Trim()).Where(s => s.Length > 0).Distinct(StringComparer.Ordinal).Take(101).ToArray();
        if (list.Length > 100 || list.Any(s => s.Length > 2048 || s.Any(char.IsControl)))
            throw new ArgumentException("Use at most 100 resources of up to 2,048 characters each.");
        return new(title, next, Array.AsReadOnly(list));
    }

    public static string Encode(Checkpoint checkpoint)
    {
        var safe = Create(checkpoint.Title, checkpoint.NextAction, checkpoint.Resources);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject(); writer.WriteNumber("version", 1);
            writer.WriteString("title", safe.Title); writer.WriteString("nextAction", safe.NextAction);
            writer.WriteStartArray("resources");
            foreach (string resource in safe.Resources) writer.WriteStringValue(resource);
            writer.WriteEndArray(); writer.WriteEndObject();
        }
        if (stream.Length > MaxBytes) throw new ArgumentException("Encoded checkpoint is too large.");
        return System.Text.Encoding.UTF8.GetString(stream.ToArray());
    }

    public static Checkpoint Decode(string json)
    {
        if (System.Text.Encoding.UTF8.GetByteCount(json) > MaxBytes) throw new ArgumentException("Checkpoint is too large.");
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 8 });
        var r = doc.RootElement;
        if (r.ValueKind != JsonValueKind.Object || !r.TryGetProperty("version", out var v) || !v.TryGetInt32(out int version) || version != 1)
            throw new ArgumentException("Unsupported checkpoint format.");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var prop in r.EnumerateObject())
            if (!seen.Add(prop.Name) || prop.Name is not ("version" or "title" or "nextAction" or "resources"))
                throw new ArgumentException("Unexpected or duplicate checkpoint field.");
        if (!r.TryGetProperty("title", out var title) || title.ValueKind != JsonValueKind.String ||
            !r.TryGetProperty("nextAction", out var next) || next.ValueKind != JsonValueKind.String ||
            !r.TryGetProperty("resources", out var resources) || resources.ValueKind != JsonValueKind.Array || resources.GetArrayLength() > 100)
            throw new ArgumentException("Invalid checkpoint fields.");
        var items = resources.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString()! : throw new ArgumentException("Resources must be strings."));
        return Create(title.GetString()!, next.GetString()!, items);
    }

    public static ResourceState Inspect(string resource)
    {
        if (Uri.TryCreate(resource, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
            return uri.UserInfo.Length == 0 ? new(resource, "Link; not probed", "Web link") : new(resource, "Embedded credentials not supported", "Unsupported");
        try
        {
            if (!Path.IsPathFullyQualified(resource) || (OperatingSystem.IsWindows() && resource.StartsWith(@"\\", StringComparison.Ordinal)))
                return new(resource, "Unsupported or not a full local path", "Unsupported");
            string full = Path.GetFullPath(resource);
            var parent = new FileInfo(full).Directory;
            for (DirectoryInfo? dir = parent; dir is not null; dir = dir.Parent)
                if ((dir.Attributes & FileAttributes.ReparsePoint) != 0)
                    return new(resource, "Linked directory unsupported", "Unsupported");
            var attributes = File.GetAttributes(full);
            if ((attributes & FileAttributes.ReparsePoint) != 0) return new(resource, "Linked resource unsupported", "Unsupported");
            return (attributes & FileAttributes.Directory) != 0 ? new(full, "Present", "Folder") : new(full, "Present", "File");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        { return new(resource, "Missing, inaccessible or unsupported", "Unknown"); }
    }

    private static string CheckpointPath(string path)
    {
        if (!Path.IsPathFullyQualified(path) || (OperatingSystem.IsWindows() && path.StartsWith(@"\\", StringComparison.Ordinal)) ||
            !Path.GetExtension(path).Equals(".json", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose a full local .json path.");
        string full = Path.GetFullPath(path);
        for (DirectoryInfo? dir = new FileInfo(full).Directory; dir is not null; dir = dir.Parent)
            if ((dir.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Linked directories are unsupported.");
        return full;
    }
    public static void SaveNew(string path, Checkpoint checkpoint)
    {
        string full = CheckpointPath(path);
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(Encode(checkpoint));
        bool created = false;
        try
        {
            using var stream = new FileStream(full, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            created = true; stream.Write(bytes); stream.Flush(true);
        }
        catch
        {
            if (created) try { File.Delete(full); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw;
        }
    }
    public static Checkpoint Load(string path)
    {
        string full = CheckpointPath(path);
        if ((File.GetAttributes(full) & FileAttributes.ReparsePoint) != 0) throw new IOException("Linked files are unsupported.");
        using var stream = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length > MaxBytes) throw new ArgumentException("Checkpoint is too large.");
        var bytes = new byte[checked((int)stream.Length)]; stream.ReadExactly(bytes);
        if (stream.ReadByte() != -1) throw new IOException("Checkpoint changed during read.");
        return Decode(new System.Text.UTF8Encoding(false, true).GetString(bytes).TrimStart('\uFEFF'));
    }
}
