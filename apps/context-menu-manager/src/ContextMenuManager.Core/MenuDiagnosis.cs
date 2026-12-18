using System.Text.RegularExpressions;

namespace ContextMenuManager.Core;

/// <summary>A legacy context-menu handler that Windows would load for the file being diagnosed.</summary>
public sealed record HandlerCandidate(string Class, string Name, string Clsid);

/// <summary>How much faster the menu became with one handler blocked.</summary>
public sealed record HandlerEffect(HandlerCandidate Handler, double MenuMsWithout, double AddedMs, bool Slow);

/// <summary>
/// Finds which legacy handlers slow a file's right-click menu: time the menu as Explorer builds it, then
/// time it again with each handler on the per-user "Blocked" list, one at a time, and restore.
/// Every temporary block carries <see cref="TestMarker"/> so only this app's own entries are ever removed.
/// </summary>
public static partial class MenuDiagnosis
{
    public const string BlockedKey = @"Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked";
    public const string TestMarker = "Explorer Doctor timing test (temporary)";
    public const string OffMarker = "Explorer Doctor: turned off by user";
    /// <summary>A handler counts as slow when blocking it saves at least this much (warm timings vary by ~10-30 ms).</summary>
    public const double SlowThresholdMs = 100;
    public const int Repeats = 6;

    [GeneratedRegex(@"^\.[A-Za-z0-9_\-]{1,32}$")]
    private static partial Regex ExtensionPattern();

    /// <summary>Median of warm timings: the first sample (cold load of every handler) is dropped.</summary>
    public static double WarmMedian(IReadOnlyList<double> samples)
    {
        if (samples.Count < 3) throw new ArgumentException("At least three timings are needed.");
        var warm = samples.Skip(1).Order().ToArray();
        return warm.Length % 2 == 1 ? warm[warm.Length / 2] : (warm[warm.Length / 2 - 1] + warm[warm.Length / 2]) / 2;
    }

    /// <summary>
    /// Registry classes whose context-menu handlers apply to a file with this extension, in the order the shell
    /// merges them. Unknown pieces (no ProgID, no perceived type) are left out.
    /// </summary>
    public static IReadOnlyList<string> FileClasses(string extension, string? progId, string? userChoiceProgId, string? perceivedType)
    {
        if (!ExtensionPattern().IsMatch(extension)) throw new ArgumentException("Choose a file with a normal extension.");
        var classes = new List<string> { "*", "AllFilesystemObjects", extension, @"SystemFileAssociations\" + extension };
        foreach (string? id in new[] { userChoiceProgId, progId })
            if (IsSafeClass(id) && !classes.Contains(id!, StringComparer.OrdinalIgnoreCase)) classes.Add(id!);
        if (IsSafeClass(perceivedType)) classes.Add(@"SystemFileAssociations\" + perceivedType);
        return classes;
    }

    private static bool IsSafeClass(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length <= 128 && !name.Contains('\\') && !name.Contains('/') && name.Trim() == name;

    /// <summary>Distinct handlers by CLSID; ones already blocked by someone else are left out (Windows never loads them).</summary>
    public static IReadOnlyList<HandlerCandidate> Candidates(IEnumerable<HandlerCandidate> registered, ISet<string> alreadyBlocked) =>
        registered.Where(h => Guid.TryParse(h.Clsid, out _))
            .Select(h => h with { Clsid = Inventory.NormalizeHandler(h.Clsid) })
            .Where(h => !alreadyBlocked.Contains(h.Clsid))
            .DistinctBy(h => h.Clsid)
            .ToArray();

    public static HandlerEffect Effect(HandlerCandidate handler, double baselineMs, double withoutMs)
    {
        double added = Math.Max(0, baselineMs - withoutMs);
        return new(handler, withoutMs, added, added >= SlowThresholdMs);
    }

    /// <summary>Values in the Blocked key that this app created with <paramref name="marker"/>; nothing else is touched.</summary>
    public static IReadOnlyList<string> OwnEntries(IReadOnlyDictionary<string, string?> blockedValues, string marker) =>
        blockedValues.Where(v => v.Value == marker).Select(v => v.Key).ToArray();

    /// <summary>Parses the timing helper's output: one invariant-culture millisecond value per line.</summary>
    public static IReadOnlyList<double> ParseTimings(string output)
    {
        var values = new List<double>();
        foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!double.TryParse(line, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double ms) || ms < 0 || ms > 600_000)
                throw new FormatException("The timing helper returned unexpected output.");
            values.Add(ms);
        }
        return values;
    }
}
