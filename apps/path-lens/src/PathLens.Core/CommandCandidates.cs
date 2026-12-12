namespace PathLens.Core;

public sealed record CommandScan(IReadOnlyList<string> Candidates, IReadOnlyList<string> Skipped);

public static class CommandCandidates
{
    public static CommandScan Scan(string command, string processPath, string pathExt, Func<string,bool> exists)
    {
        if (command.Length is < 1 or > 128 || command.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '_' and not '-' and not '.') ||
            command is "." or ".." || command.StartsWith('.'))
            throw new ArgumentException("Enter a bare command name, not a path or command line.");
        if (processPath.Length > 128_000 || pathExt.Length > 4096) throw new ArgumentException("Environment snapshot exceeds supported size.");
        var extensions = Path.HasExtension(command) ? new[] { "" } :
            pathExt.Split(';', StringSplitOptions.RemoveEmptyEntries).Where(x => x.Length is > 1 and <= 16 && x[0] == '.' && x[1..].All(char.IsAsciiLetterOrDigit))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (extensions.Length == 0) throw new ArgumentException("No supported PATHEXT entries in this process.");
        var candidates = new List<string>();
        var skipped = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string dir in processPath.Split(';'))
        {
            if (string.IsNullOrWhiteSpace(dir) || dir != dir.Trim() || dir.Contains('"') || dir.Contains('%') ||
                !Path.IsPathFullyQualified(dir) || (OperatingSystem.IsWindows() && dir.StartsWith(@"\\", StringComparison.Ordinal)))
            { skipped.Add("Unsupported, empty or unresolved directory entry"); continue; }
            foreach (string ext in extensions)
            {
                string candidate;
                try { candidate = Path.GetFullPath(Path.Combine(dir, command + ext)); }
                catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException) { skipped.Add("Invalid directory entry"); continue; }
                if (seen.Add(candidate) && exists(candidate)) candidates.Add(candidate);
            }
        }
        return new(candidates.AsReadOnly(), skipped.AsReadOnly());
    }
}
