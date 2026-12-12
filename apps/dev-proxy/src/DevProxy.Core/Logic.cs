using System.Text.Json;

namespace DevProxy.Core;

public sealed record ContractChange(string Path, string Kind, string BeforeType, string AfterType);

public static class ContractDiff
{
    private const int MaxLength = 100_000, MaxNodes = 2000;
    private static string Escape(string key) => key.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);
    private static Dictionary<string, JsonElement> Members(JsonElement value)
    {
        var result = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var prop in value.EnumerateObject())
            if (!result.TryAdd(prop.Name, prop.Value)) throw new ArgumentException("Duplicate JSON object property is unsupported.");
        return result;
    }
    private static void Check(JsonElement value, ref int nodes, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (++nodes > MaxNodes) throw new ArgumentException("JSON contains too many nodes.");
        if (value.ValueKind == JsonValueKind.Object)
            foreach (var item in Members(value).Values) Check(item, ref nodes, token);
        else if (value.ValueKind == JsonValueKind.Array)
            foreach (var item in value.EnumerateArray()) Check(item, ref nodes, token);
    }
    public static IReadOnlyList<ContractChange> Compare(string before, string after, CancellationToken token = default)
    {
        if (before.Length > MaxLength || after.Length > MaxLength) throw new ArgumentException("Each sample must be <=100,000 characters.");
        var options = new JsonDocumentOptions { MaxDepth = 32 };
        using var a = JsonDocument.Parse(before, options);
        using var b = JsonDocument.Parse(after, options);
        int nodes = 0;
        Check(a.RootElement, ref nodes, token);
        nodes = 0;
        Check(b.RootElement, ref nodes, token);
        var changes = new List<ContractChange>();
        void Add(string path, string kind, string x, string y) => changes.Add(new(path.Length == 0 ? "/" : path, kind, x, y));
        void Walk(JsonElement x, JsonElement y, string path)
        {
            token.ThrowIfCancellationRequested();
            string xt = x.ValueKind.ToString(), yt = y.ValueKind.ToString();
            if (x.ValueKind != y.ValueKind)
            { Add(path, "Type or boolean changed", xt, yt); return; }
            switch (x.ValueKind)
            {
                case JsonValueKind.Object:
                    var left = Members(x);
                    var right = Members(y);
                    foreach (string key in left.Keys.Union(right.Keys, StringComparer.Ordinal).OrderBy(k => k, StringComparer.Ordinal))
                    {
                        string next = path + "/" + Escape(key);
                        bool lx = left.TryGetValue(key, out var lv), ry = right.TryGetValue(key, out var rv);
                        if (!lx) Add(next, "Added", "Absent", rv.ValueKind.ToString());
                        else if (!ry) Add(next, "Removed", lv.ValueKind.ToString(), "Absent");
                        else Walk(lv, rv, next);
                    }
                    break;
                case JsonValueKind.Array:
                    int n = x.GetArrayLength(), m = y.GetArrayLength();
                    for (int i = 0; i < Math.Max(n, m); i++)
                    {
                        string next = path + "/" + i;
                        if (i >= n) Add(next, "Added", "Absent", y[i].ValueKind.ToString());
                        else if (i >= m) Add(next, "Removed", x[i].ValueKind.ToString(), "Absent");
                        else Walk(x[i], y[i], next);
                    }
                    break;
                case JsonValueKind.String:
                    if (!string.Equals(x.GetString(), y.GetString(), StringComparison.Ordinal)) Add(path, "Value changed", xt, yt);
                    break;
                case JsonValueKind.Number:
                    if (x.GetRawText() != y.GetRawText()) Add(path, "Number representation changed", xt, yt);
                    break;
            }
        }
        Walk(a.RootElement, b.RootElement, "");
        return changes.AsReadOnly();
    }
}
