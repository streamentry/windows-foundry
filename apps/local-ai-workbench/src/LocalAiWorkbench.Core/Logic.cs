namespace LocalAiWorkbench.Core;

public sealed record Change(string Kind, int? OldLine, int? NewLine, string Text);
public sealed record Comparison(IReadOnlyList<Change> Lines, int Added, int Removed);

public static class EvidenceDiff
{
    private static string[] Lines(string text)
    {
        if (text.Length > 100_000) throw new ArgumentException("Use at most 100,000 characters per version.");
        if (text.Length == 0) return [];
        string[] lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        if (lines.Length > 500) throw new ArgumentException("Use at most 500 lines per version.");
        return lines;
    }
    public static Comparison Compare(string before, string after, CancellationToken token = default)
    {
        var a = Lines(before);
        var b = Lines(after);
        var dp = new int[a.Length + 1, b.Length + 1];
        for (int i = a.Length - 1; i >= 0; i--)
        {
            token.ThrowIfCancellationRequested();
            for (int j = b.Length - 1; j >= 0; j--)
                dp[i,j] = a[i] == b[j] ? 1 + dp[i+1,j+1] : Math.Max(dp[i+1,j], dp[i,j+1]);
        }
        var output = new List<Change>();
        int x = 0, y = 0, added = 0, removed = 0;
        while (x < a.Length || y < b.Length)
        {
            token.ThrowIfCancellationRequested();
            if (x < a.Length && y < b.Length && a[x] == b[y])
            { output.Add(new("Unchanged", x+1, y+1, a[x])); x++; y++; }
            else if (x < a.Length && (y == b.Length || dp[x+1,y] >= dp[x,y+1]))
            { output.Add(new("Removed", x+1, null, a[x])); x++; removed++; }
            else
            { output.Add(new("Added", null, y+1, b[y])); y++; added++; }
        }
        return new(output.AsReadOnly(), added, removed);
    }
}
