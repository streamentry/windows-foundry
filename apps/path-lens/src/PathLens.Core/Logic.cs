namespace PathLens.Core;

public sealed record PathReview(int Entries, int DuplicateEntries, int EmptyEntries, string Proposed, IReadOnlyList<string> Lines);

public static class PathAnalyzer
{
    public static PathReview Analyze(string raw)
    {
        if (raw.Length == 0) return new(0, 0, 0, "", []);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var kept = new List<string>();
        var lines = new List<string>();
        int duplicates = 0, empty = 0;
        var parts = raw.Split(';');
        foreach (string original in parts)
        {
            if (string.IsNullOrWhiteSpace(original))
            {
                empty++;
                lines.Add("Empty entry");
                continue;
            }
            // Quoted/whitespace paths can be interpreted differently. Keep unchanged.
            if (original.Contains('"') || original != original.Trim() || original.Contains('%'))
            {
                kept.Add(original);
                lines.Add("Preserved (review manually): " + original);
                continue;
            }
            string key = original.Replace('/', '\\');
            // Preserve drive roots; do not resolve relative paths or expand variables.
            if (key.Length > 3) key = key.TrimEnd('\\');
            if (!seen.Add(key))
            {
                duplicates++;
                lines.Add("Duplicate: " + original);
            }
            else
            {
                kept.Add(original);
                lines.Add(original);
            }
        }
        return new(parts.Length, duplicates, empty, string.Join(';', kept), lines.AsReadOnly());
    }
}
