using System.Globalization;

namespace FileOrganizer.Core;

/// <summary>
/// Decides when the app may ask Windows to show the Store's own rating dialog. It stores only what AGENTS.md allows:
/// the number of distinct local days with a completed handoff, the last such day, the number of completions, the date
/// of the last attempt and the app version it was made in. Nothing about files, invoices or suppliers.
/// </summary>
/// <remarks>
/// Rules: at least <see cref="CompletionsNeeded"/> completed handoffs on at least <see cref="DaysNeeded"/> distinct local
/// days; at most one attempt per app version and none within <see cref="DaysBetweenAttempts"/> days of the previous one.
/// Counting a completion and reserving an attempt are separate steps, so a user who is busy when the app could ask loses
/// nothing. The attempt is written to disk (reserved) before the caller invokes the Store API, so a crash, dismissal, failure or
/// an invisible prompt can never lead to a retry. After an attempt the counters start again from zero, so a later attempt
/// needs a fresh set of qualifying sessions after both limits have expired. An unreadable state file fails closed: it is
/// treated as an attempt made today.
/// </remarks>
public sealed class ReviewBudget
{
    public const int CompletionsNeeded = 3;
    public const int DaysNeeded = 3;
    public const int DaysBetweenAttempts = 120;

    private readonly string path;
    public ReviewBudget(string path) => this.path = path;

    public sealed record State(int Days, DateOnly? LastDay, int Completions, DateOnly? LastAttempt, string? LastAttemptVersion)
    {
        public static readonly State Empty = new(0, null, 0, null, null);
    }

    /// <summary>Records one completed task on <paramref name="today"/> (local date). Returns whether an attempt is now allowed.</summary>
    public bool RecordCompletion(DateOnly today, string version) => Update(today, version, s =>
    {
        var counted = Count(s, today);
        return (counted, Eligible(counted, today, version));
    });

    /// <summary>
    /// Re-checks the rules and, if they allow it, writes the attempt to disk. Call immediately before the Store API and
    /// call that API only when this returns true. The counters restart at zero.
    /// </summary>
    public bool TryReserve(DateOnly today, string version) => Update(today, version, s =>
        Eligible(s, today, version) ? (Reserved(today, version), true) : (s, false));

    /// <summary>Read, update and write under an exclusive handle, so two app windows cannot both reserve.</summary>
    private bool Update(DateOnly today, string version, Func<State, (State, bool)> change)
    {
        string? folder = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        using var file = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        string text;
        using (var reader = new StreamReader(file, leaveOpen: true)) text = reader.ReadToEnd();
        var state = text.Length == 0 ? State.Empty : Parse(text) ?? Reserved(today, version) with { Completions = 0 };
        var (next, result) = change(state);
        file.SetLength(0);
        using (var writer = new StreamWriter(file, leaveOpen: true)) writer.Write(Format(next));
        file.Flush(flushToDisk: true);
        return result;
    }

    /// <summary>Pure rule: the state after one more completion on <paramref name="today"/>.</summary>
    public static State Count(State state, DateOnly today)
    {
        bool newDay = state.LastDay is not { } last || today > last;
        return state with
        {
            Days = state.Days + (newDay ? 1 : 0),
            LastDay = newDay ? today : state.LastDay,
            Completions = state.Completions + 1,
        };
    }

    /// <summary>Pure rule: may an attempt be made now?</summary>
    public static bool Eligible(State state, DateOnly today, string version)
    {
        bool enoughUse = state.Completions >= CompletionsNeeded && state.Days >= DaysNeeded;
        bool versionFree = !string.Equals(state.LastAttemptVersion, version, StringComparison.Ordinal);
        // A clock moved backwards (today before the last attempt) counts as too soon.
        bool waitedLongEnough = state.LastAttempt is not { } attempt || today.DayNumber - attempt.DayNumber >= DaysBetweenAttempts;
        return enoughUse && versionFree && waitedLongEnough;
    }

    private static State Reserved(DateOnly today, string version) => new(0, null, 0, today, version);

    /// <summary>The stored state; null when the file exists but cannot be read as a valid state.</summary>
    public State? Read() => File.Exists(path) ? Parse(File.ReadAllText(path)) : State.Empty;

    private static string Format(State s) => string.Join("\n",
        "version=1",
        $"days={s.Days.ToString(CultureInfo.InvariantCulture)}",
        $"lastDay={s.LastDay?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}",
        $"completions={s.Completions.ToString(CultureInfo.InvariantCulture)}",
        $"lastAttempt={s.LastAttempt?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}",
        $"lastAttemptVersion={s.LastAttemptVersion}") + "\n";

    internal static State? Parse(string text)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = line.IndexOf('=');
            if (eq <= 0) return null;
            values[line[..eq]] = line[(eq + 1)..].TrimEnd('\r');
        }
        if (!values.TryGetValue("version", out var v) || v != "1") return null;
        if (!Int(values, "days", out int days) || !Int(values, "completions", out int completions)) return null;
        if (!Day(values, "lastDay", out var lastDay) || !Day(values, "lastAttempt", out var lastAttempt)) return null;
        values.TryGetValue("lastAttemptVersion", out var attemptVersion);
        return new State(days, lastDay, completions, lastAttempt, string.IsNullOrEmpty(attemptVersion) ? null : attemptVersion);
    }

    private static bool Int(Dictionary<string, string> values, string key, out int value) =>
        int.TryParse(values.GetValueOrDefault(key), NumberStyles.None, CultureInfo.InvariantCulture, out value);

    private static bool Day(Dictionary<string, string> values, string key, out DateOnly? value)
    {
        value = null;
        string raw = values.GetValueOrDefault(key) ?? "";
        if (raw.Length == 0) return true;
        if (!DateOnly.TryParseExact(raw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return false;
        value = d;
        return true;
    }
}
