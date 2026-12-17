namespace PathLens.Core;

public enum ShellKind { Cmd, PowerShell }
public enum EntryScope { Session, System, User, CurrentFolder }
public enum HitKind { Program, Script, AppAlias, OpenedByAssociation, ShellCommand }

/// <summary>Why a result is not certain. Only reasons met before the first match make it unknown.</summary>
public enum UnknownReason { PowerShellCommandsNotReported, RelativeEntryWithoutFolder, NetworkFolderNotChecked, CmdFolderNotReported }

/// <summary>What explains the result. The app turns each into localized text.</summary>
public enum Finding
{
    NotFound, ShellCommandFirst, AppAliasFirst, ScriptFirst, OpenedByAssociation, CurrentFolderFirst,
    SystemBeforeUser, OtherFileSameFolder, IgnoredQuotedEntry, IgnoredPaddedEntry, IgnoredUnexpandedEntry, StaleSession,
}

public sealed record PathEntry(string Raw, EntryScope Scope);
public sealed record Hit(string Target, HitKind Kind, PathEntry? Entry);

public enum StopState { Match, Shadowed, NoMatch, Skipped, Duplicate, NotChecked }

/// <summary>One stop on the route: a PATH entry (or the current folder) and what the shell found there.</summary>
public sealed record RouteStop(PathEntry Entry, string? Folder, StopState State, Finding? SkipReason, IReadOnlyList<string> Files);

public sealed record Resolution(Hit? First, IReadOnlyList<Hit> Later, IReadOnlyList<UnknownReason> Unknowns, IReadOnlyList<Finding> Findings,
    IReadOnlyList<RouteStop> Route)
{
    public bool Known => Unknowns.Count == 0;
}

/// <param name="ShellCommands">PowerShell only: aliases, functions and cmdlets with this name, in the order the shell's
/// own report lists them (for example "Alias where"). Null when no report was pasted.</param>
public sealed record ResolveInput(string Command, ShellKind Shell, IReadOnlyList<PathEntry> Path, string PathExt,
    string? CurrentFolder, bool SkipCurrentFolder = false, IReadOnlyList<string>? ShellCommands = null);

public interface IFileProbe
{
    /// <summary>The file's path as spelled on disk, or null when it does not exist.</summary>
    string? Find(string path);
    bool IsAppAlias(string path);
}

/// <summary>
/// Predicts what cmd or Windows PowerShell 5.1 runs for a bare command name, without running anything. The rules were
/// measured on real shells (PRODUCT.md, "How the shells resolve a name"); anything the rules cannot see makes the result
/// unknown rather than a guess.
/// </summary>
public static class CommandResolver
{
    public const int MaxHits = 64;

    // cmd.exe internal commands run before any file on PATH.
    private static readonly HashSet<string> CmdInternal = new(StringComparer.OrdinalIgnoreCase)
    {
        "assoc", "break", "call", "cd", "chdir", "cls", "color", "copy", "date", "del", "dir", "dpath", "echo", "endlocal",
        "erase", "exit", "for", "ftype", "goto", "if", "keys", "md", "mkdir", "mklink", "move", "path", "pause", "popd",
        "prompt", "pushd", "rd", "rem", "ren", "rename", "rmdir", "set", "setlocal", "shift", "start", "time", "title",
        "type", "ver", "verify", "vol",
    };

    public static void ValidateName(string command)
    {
        if (command.Length is < 1 or > 128 || command.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '_' and not '-' and not '.') ||
            command.StartsWith('.') || command.EndsWith('.'))
            throw new ArgumentException("Enter a bare command name, not a path or command line.");
    }

    public static IReadOnlyList<string> Extensions(string pathExt) =>
        pathExt.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Where(x => x.Length is > 1 and <= 16 && x[0] == '.' && x[1..].All(char.IsAsciiLetterOrDigit))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    /// <summary>The PATH a newly started process gets: system entries, then user entries.</summary>
    public static IReadOnlyList<PathEntry> NewProcessPath(string system, string user, Func<string, string> expand) =>
        [.. Split(expand(system), EntryScope.System), .. Split(expand(user), EntryScope.User)];

    public static IReadOnlyList<PathEntry> Split(string path, EntryScope scope)
    {
        if (path.Length > 128_000) throw new ArgumentException("PATH exceeds the supported size.");
        return path.Split(';').Select(x => new PathEntry(x, scope)).ToArray();
    }

    public static Resolution Resolve(ResolveInput input, IFileProbe probe)
    {
        ValidateName(input.Command);
        var hits = new List<Hit>();
        var unknowns = new List<UnknownReason>();
        var findings = new List<Finding>();
        void Unknown(UnknownReason r) { if (hits.Count == 0 && !unknowns.Contains(r)) unknowns.Add(r); }
        void Note(Finding f) { if (!findings.Contains(f)) findings.Add(f); }

        if (input.Shell == ShellKind.Cmd && CmdInternal.Contains(input.Command))
            hits.Add(new Hit(input.Command, HitKind.ShellCommand, null));
        if (input.Shell == ShellKind.PowerShell)
        {
            if (input.ShellCommands is null) Unknown(UnknownReason.PowerShellCommandsNotReported);
            else hits.AddRange(input.ShellCommands.Take(MaxHits).Select(x => new Hit(x, HitKind.ShellCommand, null)));
        }

        string[] names = CandidateNames(input);
        Hit? firstFile = null;
        var entries = new List<PathEntry>();
        if (input.Shell == ShellKind.Cmd && !input.SkipCurrentFolder)
        {
            if (input.CurrentFolder is null) Unknown(UnknownReason.CmdFolderNotReported);
            else entries.Add(new PathEntry(input.CurrentFolder, EntryScope.CurrentFolder));
        }
        entries.AddRange(input.Path);
        var seenDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var route = new List<RouteStop>();
        foreach (var entry in entries)
        {
            Finding? skip = null;
            bool notChecked = false;
            string? dir = Folder(entry, input, r => { notChecked = true; Unknown(r); }, f => { skip = f; Note(f); });
            if (dir is null)
            {
                if (entry.Raw.Length > 0) route.Add(new RouteStop(entry, null, notChecked ? StopState.NotChecked : StopState.Skipped, skip, []));
                continue;
            }
            if (!seenDirs.Add(dir)) { route.Add(new RouteStop(entry, dir, StopState.Duplicate, null, [])); continue; }
            int inThisFolder = 0;
            var found = new List<string>();
            foreach (string name in names)
            {
                string? candidate = probe.Find(Path.Combine(dir, name));
                if (candidate is null) continue;
                inThisFolder++;
                found.Add(candidate);
                var hit = new Hit(candidate, Kind(candidate, probe), entry);
                firstFile ??= hit;
                if (hits.Count < MaxHits) hits.Add(hit);
            }
            if (inThisFolder > 1 && ReferenceEquals(firstFile?.Entry, entry)) Note(Finding.OtherFileSameFolder);
            var state = found.Count == 0 ? StopState.NoMatch : ReferenceEquals(firstFile?.Entry, entry) && hits[0] == firstFile ? StopState.Match : StopState.Shadowed;
            if (route.Count < 4096) route.Add(new RouteStop(entry, dir, state, null, found));
        }

        var first = hits.FirstOrDefault();
        if (first is null) Note(Finding.NotFound);
        else
        {
            Finding? kind = first.Kind switch
            {
                HitKind.ShellCommand => Finding.ShellCommandFirst,
                HitKind.AppAlias => Finding.AppAliasFirst,
                HitKind.Script => Finding.ScriptFirst,
                HitKind.OpenedByAssociation => Finding.OpenedByAssociation,
                _ => null,
            };
            if (kind is { } k) Note(k);
            if (first.Entry?.Scope == EntryScope.CurrentFolder) Note(Finding.CurrentFolderFirst);
            if (first.Entry?.Scope == EntryScope.System && hits.Skip(1).Any(h => h.Entry?.Scope == EntryScope.User)) Note(Finding.SystemBeforeUser);
        }
        return new(first, hits.Skip(1).ToArray(), unknowns.ToArray(), findings.ToArray(), route.ToArray());
    }

    /// <summary>True when a new terminal would run something other than this session (<see cref="Finding.StaleSession"/>).</summary>
    public static bool IsStale(Resolution session, Resolution newTerminal) =>
        session.Known && newTerminal.Known &&
        !string.Equals(session.First?.Target, newTerminal.First?.Target, StringComparison.OrdinalIgnoreCase);

    private static string[] CandidateNames(ResolveInput input)
    {
        var exts = Extensions(input.PathExt);
        string ext = Path.GetExtension(input.Command);
        bool typedExtension = exts.Contains(ext, StringComparer.OrdinalIgnoreCase) ||
            (input.Shell == ShellKind.PowerShell && ext.Equals(".ps1", StringComparison.OrdinalIgnoreCase));
        if (typedExtension) return [input.Command];
        var names = exts.Select(x => input.Command + x);
        // Measured: PowerShell tries .ps1 first, then PATHEXT order, then a file named exactly as typed.
        return input.Shell == ShellKind.PowerShell ? [input.Command + ".ps1", .. names, input.Command] : names.ToArray();
    }

    private static string? Folder(PathEntry entry, ResolveInput input, Action<UnknownReason> unknown, Action<Finding> note)
    {
        string raw = entry.Raw;
        if (raw.Length == 0) return null;
        if (raw != raw.Trim()) { note(Finding.IgnoredPaddedEntry); return null; }
        if (raw.Contains('"'))
        {
            // Measured: cmd strips surrounding quotes; PowerShell 5.1 skips the entry.
            if (input.Shell == ShellKind.Cmd && raw.Length > 2 && raw[0] == '"' && raw[^1] == '"' && !raw[1..^1].Contains('"')) raw = raw[1..^1];
            else { note(Finding.IgnoredQuotedEntry); return null; }
        }
        if (raw.Contains('%')) { note(Finding.IgnoredUnexpandedEntry); return null; }
        if (raw.StartsWith(@"\\", StringComparison.Ordinal) || raw.StartsWith("//", StringComparison.Ordinal))
        { unknown(UnknownReason.NetworkFolderNotChecked); return null; }
        try
        {
            if (!Path.IsPathFullyQualified(raw))
            {
                if (input.CurrentFolder is null) { unknown(UnknownReason.RelativeEntryWithoutFolder); return null; }
                raw = Path.Combine(input.CurrentFolder, raw);
            }
            return Path.GetFullPath(raw);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return null; }
    }

    private static HitKind Kind(string path, IFileProbe probe)
    {
        string ext = Path.GetExtension(path);
        if (ext.Equals(".ps1", StringComparison.OrdinalIgnoreCase)) return HitKind.Script;
        if (probe.IsAppAlias(path)) return HitKind.AppAlias;
        return ext.Length == 0 ? HitKind.OpenedByAssociation : HitKind.Program;
    }
}
