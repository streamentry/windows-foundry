using System.Text.RegularExpressions;

namespace DesktopOrganizer.Core;

/// <summary>What a shortcut points at, as stored in the file (never resolved or executed).</summary>
public sealed record LinkTarget(string Name, string Target, string WorkingDirectory);

public enum RepairState { Ok, Repaired, Ambiguous, Missing, Unsupported }

/// <summary>The plan for one shortcut. Only <see cref="RepairState.Repaired"/> changes anything, and only in the copy.</summary>
public sealed record RepairPlan(string Name, string OldTarget, RepairState State, string? NewTarget, string? NewWorkingDirectory, string Rule, IReadOnlyList<string> Candidates);

/// <summary>Old and new home folders and the fixed drives to try. Filesystem access is passed in so the rules are testable.</summary>
public sealed record MigrationContext(string OldHome, string NewHome, IReadOnlyList<string> DriveRoots, Func<string, bool> FileExists, Func<string, bool> DirectoryExists, Func<string, IEnumerable<string>> ListDirectories);

/// <summary>
/// Finds where a moved shortcut target went, using explicit rules only: old home → new home, known folders redirected
/// into OneDrive (or back), Program Files ↔ Program Files (x86), another drive letter, and another version folder.
/// A shortcut is repaired only when exactly one candidate exists; several are reported as ambiguous and none as missing.
/// </summary>
public static partial class Retarget
{
    private const StringComparison Ci = StringComparison.OrdinalIgnoreCase;
    private static readonly string[] KnownFolders = ["Desktop", "Documents", "Pictures", "Music", "Videos"];

    [GeneratedRegex(@"^(?<home>[A-Za-z]:\\Users\\[^\\]+)\\", RegexOptions.IgnoreCase)]
    private static partial Regex HomePrefix();
    [GeneratedRegex(@"\d+(?:\.\d+)+")]
    private static partial Regex DottedVersion();

    /// <summary>The most common X:\Users\name prefix among targets, for the user to confirm.</summary>
    public static string? GuessOldHome(IEnumerable<string> targets) =>
        targets.Select(t => HomePrefix().Match(t)).Where(m => m.Success).GroupBy(m => m.Groups["home"].Value, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();

    public static RepairPlan Plan(LinkTarget link, MigrationContext c)
    {
        string t = link.Target.Trim();
        if (t.Length == 0 || !Path.IsPathFullyQualified(t) || t.StartsWith(@"\\", StringComparison.Ordinal))
            return new(link.Name, t, RepairState.Unsupported, null, null, "Not a local file path (network, URL or shell item); copied unchanged.", []);
        if (c.FileExists(t) || c.DirectoryExists(t)) return new(link.Name, t, RepairState.Ok, null, null, "Target exists.", []);

        // Each candidate keeps the names of the rules that produced it.
        var candidates = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [t] = "" };
        void Grow(Func<string, IEnumerable<string>> rule, string name)
        {
            foreach (var (path, rules) in candidates.ToArray())
                foreach (string next in rule(path))
                    candidates.TryAdd(next, rules.Length == 0 ? name : rules + " + " + name);
        }
        Grow(p => Home(p, c), "home folder");
        Grow(p => OneDrive(p, c), "OneDrive folder");
        Grow(ProgramFiles, "Program Files (x86)");
        Grow(p => Drive(p, c), "drive letter");
        Grow(p => Version(p, c), "other version folder");

        var found = candidates.Where(kv => kv.Key != t && (c.FileExists(kv.Key) || c.DirectoryExists(kv.Key))).ToArray();
        if (found.Length == 0) return new(link.Name, t, RepairState.Missing, null, null, "No supported rule finds this target. Left unchanged.", []);
        if (found.Length > 1) return new(link.Name, t, RepairState.Ambiguous, null, null, "Several possible targets. Left unchanged; choose one yourself.", found.Select(f => f.Key).Order(StringComparer.OrdinalIgnoreCase).ToArray());
        string target = found[0].Key;
        return new(link.Name, t, RepairState.Repaired, target, WorkingDirectory(link, target, c), found[0].Value, [target]);
    }

    private static string? WorkingDirectory(LinkTarget link, string newTarget, MigrationContext c)
    {
        string wd = link.WorkingDirectory.Trim();
        if (wd.Length == 0 || c.DirectoryExists(wd)) return null; // keep as stored
        string? oldDir = Path.GetDirectoryName(link.Target), newDir = Path.GetDirectoryName(newTarget);
        if (oldDir is not null && newDir is not null && wd.Equals(oldDir, Ci)) return newDir;
        return Home(wd, c).FirstOrDefault(c.DirectoryExists);
    }

    private static IEnumerable<string> Home(string p, MigrationContext c)
    {
        string oldHome = Path.TrimEndingDirectorySeparator(c.OldHome), newHome = Path.TrimEndingDirectorySeparator(c.NewHome);
        if (oldHome.Length > 0 && !oldHome.Equals(newHome, Ci) && p.StartsWith(oldHome + "\\", Ci)) yield return newHome + p[oldHome.Length..];
    }

    private static IEnumerable<string> OneDrive(string p, MigrationContext c)
    {
        string home = Path.TrimEndingDirectorySeparator(c.NewHome);
        if (!p.StartsWith(home + "\\", Ci)) yield break;
        string rest = p[(home.Length + 1)..];
        string first = rest.Split('\\')[0];
        if (KnownFolders.Contains(first, StringComparer.OrdinalIgnoreCase))
        {
            if (!c.DirectoryExists(home)) yield break;
            foreach (string od in c.ListDirectories(home).Where(d => Path.GetFileName(d).StartsWith("OneDrive", Ci)))
                yield return Path.Combine(od, rest);
        }
        else if (first.StartsWith("OneDrive", Ci) && rest.Contains('\\'))
        {
            string inner = rest[(first.Length + 1)..];
            if (KnownFolders.Contains(inner.Split('\\')[0], StringComparer.OrdinalIgnoreCase)) yield return Path.Combine(home, inner);
        }
    }

    private static IEnumerable<string> ProgramFiles(string p)
    {
        if (p.Contains(@"\Program Files (x86)\", Ci)) yield return p.Replace(@"\Program Files (x86)\", @"\Program Files\", Ci);
        else if (p.Contains(@"\Program Files\", Ci)) yield return p.Replace(@"\Program Files\", @"\Program Files (x86)\", Ci);
    }

    private static IEnumerable<string> Drive(string p, MigrationContext c)
    {
        if (p.Length < 3 || p[1] != ':') yield break;
        foreach (string root in c.DriveRoots)
            if (root.Length >= 2 && char.ToUpperInvariant(root[0]) != char.ToUpperInvariant(p[0])) yield return char.ToUpperInvariant(root[0]) + p[1..];
    }

    /// <summary>"Tool 2.1\tool.exe" → every sibling such as "Tool 2.4" (newer or older) that differs only in its numbers and holds the same file.</summary>
    private static IEnumerable<string> Version(string p, MigrationContext c)
    {
        string[] parts = p.Split('\\');
        for (int i = parts.Length - 2; i >= 1; i--)
        {
            // Only a dotted version (2.1, 1.9.0) may differ; the rest of the name must match exactly, so "p0" never becomes "p1".
            var versions = DottedVersion().Matches(parts[i]);
            if (versions.Count != 1) continue;
            string parent = string.Join('\\', parts[..i]) + (i == 1 ? "\\" : "");
            if (!c.DirectoryExists(parent)) continue;
            var v = versions[0];
            var shape = new Regex("^" + Regex.Escape(parts[i][..v.Index]) + @"\d+(?:\.\d+)+" + Regex.Escape(parts[i][(v.Index + v.Length)..]) + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            foreach (string sibling in c.ListDirectories(parent))
            {
                string name = Path.GetFileName(sibling);
                if (name.Equals(parts[i], Ci) || !shape.IsMatch(name)) continue;
                yield return string.Join('\\', parts[..i].Append(name).Concat(parts[(i + 1)..]));
            }
        }
    }
}
