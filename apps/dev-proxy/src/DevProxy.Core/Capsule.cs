using System.Buffers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DevProxy.Core;

/// <summary>One contract finding. Values are never included, only paths and JSON kinds.</summary>
public sealed record DriftChange(string Path, string Kind, bool Breaking);

/// <summary>
/// Compares the shape of two responses, not their values: removed or missing required fields, type changes and
/// fields that became null are breaking; added fields are reported as information; changed values, array lengths
/// (pagination) and key order are ignored. Array items are merged, so a field missing from some baseline items is optional.
/// </summary>
public static class ContractDrift
{
    private const int MaxLength = 2_000_000, MaxNodes = 200_000;

    private sealed class Shape
    {
        public readonly Dictionary<string, int> ObjectCount = new(StringComparer.Ordinal);   // instances of objects at a path
        public readonly Dictionary<string, int> MemberCount = new(StringComparer.Ordinal);   // instances of a member path
        public readonly Dictionary<string, HashSet<string>> Types = new(StringComparer.Ordinal);
        public int Nodes;
    }

    private static string Kind(JsonValueKind k) => k switch
    {
        JsonValueKind.True or JsonValueKind.False => "Boolean",
        _ => k.ToString(),
    };

    private static string Escape(string key) => key.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);

    private static void Collect(JsonElement e, string path, Shape s, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (++s.Nodes > MaxNodes) throw new ArgumentException("JSON contains too many values.");
        string key = path.Length == 0 ? "/" : path;
        if (!s.Types.TryGetValue(key, out var types)) s.Types[key] = types = new(StringComparer.Ordinal);
        types.Add(Kind(e.ValueKind));
        if (e.ValueKind == JsonValueKind.Object)
        {
            s.ObjectCount[key] = s.ObjectCount.GetValueOrDefault(key) + 1;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in e.EnumerateObject())
            {
                if (!seen.Add(p.Name)) throw new ArgumentException("Duplicate JSON object property is unsupported.");
                string child = path + "/" + Escape(p.Name);
                s.MemberCount[child] = s.MemberCount.GetValueOrDefault(child) + 1;
                Collect(p.Value, child, s, token);
            }
        }
        else if (e.ValueKind == JsonValueKind.Array)
            foreach (var item in e.EnumerateArray()) Collect(item, path + "/[]", s, token);
    }

    private static Shape Read(string json, CancellationToken token)
    {
        if (json.Length > MaxLength) throw new ArgumentException("Each sample must be at most 2,000,000 characters.");
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 64 });
        var s = new Shape();
        Collect(doc.RootElement, "", s, token);
        return s;
    }

    private static string Parent(string path) { int i = path.LastIndexOf('/'); return i <= 0 ? "/" : path[..i]; }

    public static IReadOnlyList<DriftChange> Compare(string baseline, string current, CancellationToken token = default)
    {
        Shape a = Read(baseline, token), b = Read(current, token);
        var found = new List<DriftChange>();
        var reported = new List<string>();
        bool UnderReported(string p) => reported.Exists(r => p.StartsWith(r + "/", StringComparison.Ordinal));
        void Add(string p, string kind, bool breaking) { if (UnderReported(p)) return; found.Add(new(p, kind, breaking)); reported.Add(p); }

        foreach (string path in a.Types.Keys.OrderBy(p => p, StringComparer.Ordinal))
        {
            if (UnderReported(path)) continue;
            bool member = a.MemberCount.ContainsKey(path);
            if (member)
            {
                string parent = Parent(path);
                int baseParents = a.ObjectCount.GetValueOrDefault(parent), baseSeen = a.MemberCount[path];
                int newParents = b.ObjectCount.GetValueOrDefault(parent), newSeen = b.MemberCount.GetValueOrDefault(path);
                if (newParents == 0) continue; // nothing to judge against (for example an empty page)
                bool required = baseSeen == baseParents;
                if (newSeen == 0) { if (required) Add(path, "Removed", true); continue; }
                if (required && newSeen < newParents) { Add(path, "Missing from some items", true); continue; }
            }
            if (!b.Types.TryGetValue(path, out var newTypes)) continue;
            var oldTypes = a.Types[path];
            var oldValueTypes = oldTypes.Where(t => t != "Null").ToHashSet(StringComparer.Ordinal);
            var added = newTypes.Except(oldTypes, StringComparer.Ordinal).ToArray();
            var changed = added.Where(t => t != "Null").ToArray();
            if (changed.Length > 0 && oldValueTypes.Count > 0)
                Add(path, $"Type changed {string.Join("/", oldValueTypes.Order(StringComparer.Ordinal))} → {string.Join("/", newTypes.Where(t => t != "Null").Order(StringComparer.Ordinal))}", true);
            else if (added.Contains("Null"))
                Add(path, "Now null", true);
            else if (changed.Length > 0)
                Add(path, "Now has a value", false);
        }
        foreach (string path in b.MemberCount.Keys.Where(p => !a.Types.ContainsKey(p)).OrderBy(p => p, StringComparer.Ordinal))
            if (a.ObjectCount.ContainsKey(Parent(path))) Add(path, "Added", false);
        return found.OrderByDescending(c => c.Breaking).ThenBy(c => c.Path, StringComparer.Ordinal).ToArray();
    }

    public static string Report(IReadOnlyList<DriftChange> changes)
    {
        int breaking = changes.Count(c => c.Breaking);
        var sb = new StringBuilder($"Breaking changes: {breaking}. Other contract notes: {changes.Count - breaking}. Changed values, array lengths and key order are ignored.");
        foreach (var c in changes) sb.Append('\n').Append(c.Breaking ? "BREAKING " : "note     ").Append(c.Path).Append(": ").Append(c.Kind);
        return sb.ToString();
    }
}

/// <summary>
/// Default-deny sanitizer: strings under sensitive names and strings that look like credentials or e-mail addresses
/// are replaced, keeping their JSON kind so the contract is unchanged. Every replaced value is collected so the caller
/// can prove none of them appears in what it exports.
/// </summary>
public static partial class Sanitizer
{
    public const string Mask = "[REDACTED]";

    /// <summary>Characters such as + and &amp; are written as they are, so the leak check sees exactly what a reader sees.</summary>
    internal static readonly JsonWriterOptions Writer = new() { Indented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private static readonly string[] SensitiveParts = ["password", "passwd", "secret", "token", "apikey", "authorization", "cookie", "session", "signature", "credential", "privatekey", "accesskey", "ssn", "cardnumber", "cvv", "otp", "bearer"];
    private static readonly string[] SensitiveExact = ["auth", "key", "pin", "sig", "pwd", "code"];

    [GeneratedRegex(@"eyJ[A-Za-z0-9_-]{5,}\.[A-Za-z0-9_-]{5,}\.[A-Za-z0-9_-]*|(?i:bearer|basic)\s+[A-Za-z0-9._~+/=-]{8,}|\b(?:sk|pk|rk)_(?:live|test)_[A-Za-z0-9]{8,}|\bgh[pousr]_[A-Za-z0-9]{20,}|\bxox[abprs]-[A-Za-z0-9-]{10,}|\bAKIA[0-9A-Z]{16}\b|[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}")]
    private static partial Regex SecretLike();

    public static bool IsSensitiveName(string name)
    {
        string n = new string(name.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        return SensitiveExact.Contains(n) || SensitiveParts.Any(p => n.Contains(p, StringComparison.Ordinal));
    }

    public static bool LooksSecret(string value) => SecretLike().IsMatch(value);

    /// <summary>Returns the sanitized JSON (indented) and adds every removed original value to <paramref name="removed"/>.</summary>
    public static string Json(string json, ISet<string> removed)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 64 });
        var buffer = new ArrayBufferWriter<byte>();
        using (var w = new Utf8JsonWriter(buffer, Writer))
            Write(doc.RootElement, w, false, removed);
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static void Write(JsonElement e, Utf8JsonWriter w, bool sensitive, ISet<string> removed)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.Object:
                w.WriteStartObject();
                foreach (var p in e.EnumerateObject())
                {
                    bool nameIsSecret = LooksSecret(p.Name);
                    if (nameIsSecret) removed.Add(p.Name);
                    w.WritePropertyName(nameIsSecret ? Mask : p.Name);
                    Write(p.Value, w, sensitive || IsSensitiveName(p.Name), removed);
                }
                w.WriteEndObject();
                break;
            case JsonValueKind.Array:
                w.WriteStartArray();
                foreach (var item in e.EnumerateArray()) Write(item, w, sensitive, removed);
                w.WriteEndArray();
                break;
            case JsonValueKind.String:
                string s = e.GetString()!;
                if (s == Mask) w.WriteStringValue(Mask); // already sanitized: running twice must give the same result
                else if (sensitive || LooksSecret(s)) { if (s.Length > 0) removed.Add(s); w.WriteStringValue(s.Length == 0 ? "" : Mask); }
                else w.WriteStringValue(s);
                break;
            case JsonValueKind.Number:
                if (sensitive) { removed.Add(e.GetRawText()); w.WriteNumberValue(0); } else e.WriteTo(w);
                break;
            default:
                e.WriteTo(w);
                break;
        }
    }

    /// <summary>Keeps scheme, host and path; replaces every query value and any secret-looking path segment.</summary>
    public static string Url(string url, ISet<string> removed)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps))
            throw new ArgumentException("The HAR entry has no http or https address.");
        if (u.UserInfo.Length > 0) removed.Add(Uri.UnescapeDataString(u.UserInfo));
        var segments = u.AbsolutePath.Split('/').Select(seg =>
        {
            string raw = Uri.UnescapeDataString(seg);
            if (!LooksSecret(raw)) return seg;
            removed.Add(raw);
            return "REDACTED";
        });
        var sb = new StringBuilder(u.Scheme).Append("://").Append(u.Host);
        if (!u.IsDefaultPort) sb.Append(':').Append(u.Port);
        sb.Append(string.Join('/', segments));
        string query = u.Query.TrimStart('?');
        if (query.Length > 0)
        {
            var parts = query.Split('&', StringSplitOptions.RemoveEmptyEntries).Select(pair =>
            {
                int eq = pair.IndexOf('=');
                string name = eq < 0 ? pair : pair[..eq];
                // Every value is replaced; sensitive or credential-like ones are also checked for in the export.
                string value = eq >= 0 ? Uri.UnescapeDataString(pair[(eq + 1)..].Replace('+', ' ')) : "";
                if (value.Length > 0 && (IsSensitiveName(Uri.UnescapeDataString(name)) || LooksSecret(value))) removed.Add(value);
                return eq < 0 ? name : name + "=REDACTED";
            });
            sb.Append('?').Append(string.Join('&', parts));
        }
        return sb.ToString();
    }

    /// <summary>How many removed values (6+ characters) still appear in <paramref name="exported"/>, plus credential-looking strings. Must be 0.</summary>
    public static int Leaks(string exported, IEnumerable<string> removed) =>
        removed.Where(r => r.Length >= 6).Count(r => exported.Contains(r, StringComparison.Ordinal)) + SecretLike().Matches(exported).Count;
}

/// <summary>One JSON response taken from a HAR file. Headers and cookies are never kept.</summary>
public sealed record HarResponse(string Method, string Url, int Status, string ContentType, string Body);

public static class Har
{
    public const long MaxBytes = 50_000_000;

    /// <summary>JSON responses in the HAR, in file order. Base64 bodies are decoded; non-JSON entries are skipped.</summary>
    public static IReadOnlyList<HarResponse> JsonResponses(string har)
    {
        using var doc = JsonDocument.Parse(har, new JsonDocumentOptions { MaxDepth = 64 });
        if (!doc.RootElement.TryGetProperty("log", out var log) || !log.TryGetProperty("entries", out var entries) || entries.ValueKind != JsonValueKind.Array)
            throw new ArgumentException("This is not a HAR file (no log.entries).");
        var list = new List<HarResponse>();
        foreach (var e in entries.EnumerateArray())
        {
            if (!e.TryGetProperty("request", out var req) || !e.TryGetProperty("response", out var res)) continue;
            if (!res.TryGetProperty("content", out var content)) continue;
            string mime = content.TryGetProperty("mimeType", out var m) ? m.GetString() ?? "" : "";
            if (!mime.Contains("json", StringComparison.OrdinalIgnoreCase)) continue;
            if (!content.TryGetProperty("text", out var t) || t.ValueKind != JsonValueKind.String) continue;
            string body = t.GetString()!;
            if (content.TryGetProperty("encoding", out var enc) && string.Equals(enc.GetString(), "base64", StringComparison.OrdinalIgnoreCase))
                body = Encoding.UTF8.GetString(Convert.FromBase64String(body));
            list.Add(new(req.TryGetProperty("method", out var me) ? me.GetString() ?? "GET" : "GET",
                req.TryGetProperty("url", out var u) ? u.GetString() ?? "" : "",
                res.TryGetProperty("status", out var st) && st.TryGetInt32(out int code) ? code : 0,
                mime.Split(';')[0].Trim(), body));
        }
        return list;
    }

    /// <summary>
    /// Everything in a HAR entry's headers, cookies and query that must never be exported: collected so the export can be
    /// checked against it even though headers are not copied.
    /// </summary>
    public static void CollectExcluded(string har, ISet<string> removed)
    {
        using var doc = JsonDocument.Parse(har, new JsonDocumentOptions { MaxDepth = 64 });
        foreach (var e in doc.RootElement.GetProperty("log").GetProperty("entries").EnumerateArray())
            foreach (string side in new[] { "request", "response" })
                if (e.TryGetProperty(side, out var part))
                    foreach (string list in new[] { "headers", "cookies", "queryString" })
                        if (part.TryGetProperty(list, out var items) && items.ValueKind == JsonValueKind.Array)
                            foreach (var h in items.EnumerateArray())
                                if (h.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.String)
                                {
                                    // Every cookie, plus header and query values with sensitive names or credential-like content.
                                    // (Ordinary headers such as Host are not exported either, but are not secrets to look for.)
                                    string name = h.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                                    string value = v.GetString()!;
                                    if (list == "cookies" || Sanitizer.IsSensitiveName(name) || Sanitizer.LooksSecret(value))
                                        removed.Add(value);
                                }
    }
}

/// <summary>The exported regression capsule: request line, status, content type and sanitized body. Nothing else.</summary>
public static class CapsuleFile
{
    public static string Build(HarResponse r, string sanitizedBody, ISet<string> removed, out int leaks)
    {
        string url = Sanitizer.Url(r.Url, removed);
        var buffer = new ArrayBufferWriter<byte>();
        using (var w = new Utf8JsonWriter(buffer, Sanitizer.Writer))
        {
            w.WriteStartObject();
            w.WriteNumber("capsule", 1);
            w.WriteStartObject("request"); w.WriteString("method", r.Method); w.WriteString("url", url); w.WriteEndObject();
            w.WriteStartObject("response"); w.WriteNumber("status", r.Status); w.WriteString("contentType", r.ContentType);
            w.WritePropertyName("body");
            using (var body = JsonDocument.Parse(sanitizedBody)) body.RootElement.WriteTo(w);
            w.WriteEndObject();
            w.WriteString("excluded", "All headers except content type, all cookies, every query value and every redacted body value.");
            w.WriteEndObject();
        }
        string text = Encoding.UTF8.GetString(buffer.WrittenSpan);
        leaks = Sanitizer.Leaks(text, removed);
        return text;
    }
}
