namespace PathLens.Core;

// Command Doctor: predicts which file a bare command name runs in a NEW cmd.exe or Windows PowerShell 5.1 session,
// compares it with output pasted from the window where the problem happens, and explains what a user-scope
// PATH change can and cannot fix. Nothing here executes a candidate or user input.
//
// Resolution rules measured with fixture scripts on Windows 11 Pro 26200 (cmd.exe, Windows PowerShell 5.1.26100),
// see ShellGroundTruthTests:
//   cmd  : internal commands (ver, dir, ...) win over files; then the current directory unless
//          NoDefaultCurrentDirectoryInExePath is set; then PATH entries in order; per directory, PATHEXT order;
//          quoted entries are unquoted and searched; entries with a leading or trailing space are skipped;
//          relative entries resolve against the current directory; .ps1 and extensionless files are never run.
//   ps5.1: aliases, functions and cmdlets win over files; the current directory is never searched; per PATH entry,
//          name.ps1 first, then PATHEXT order, then a file named exactly as typed (opened with its file association,
//          not run); directory order beats extension order; quoted entries and entries with a trailing space are
//          ignored, a leading space is tolerated; relative entries resolve against the current directory.
//   where.exe ignores quoted entries and NoDefaultCurrentDirectoryInExePath, lists the matches inside one folder
//          alphabetically (.bat, .cmd, .exe) and does not know cmd's internal commands, so its first line can differ
//          from what cmd runs. Ported real-shell cases: tests/PathLens.Tests/Fixtures/resolution-cases.json.

public enum Shell { Cmd, WindowsPowerShell }
public enum PathScope { System, User }
public enum FileKind { Missing, File, AppExecutionAlias }

public enum CommandVerdict
{
    Resolves,              // one candidate, it runs
    ShadowedDuplicate,     // several candidates; the first runs
    ShellBuiltinWins,      // a PowerShell alias, function or cmdlet runs instead of any file
    AppExecutionAliasWins, // a WindowsApps app execution alias (for example the Store python stub) runs
    StaleSession,          // the pasted window resolves differently from a new session
    NotFound,
    Unknown,               // a rule this product has not verified decides the outcome
}

public sealed record PathEntry(string Raw, PathScope Scope, int Index);

public sealed record Candidate(string FilePath, PathEntry? Entry, bool FromCurrentDirectory, FileKind Kind)
{
    public string Source => FromCurrentDirectory ? "current directory" :
        $"{(Entry!.Scope == PathScope.System ? "system" : "user")} PATH entry {Entry.Index + 1}: {Entry.Raw}";
}

public sealed record ObservedItem(string Kind, string Value);

public sealed record CommandDiagnosis(
    CommandVerdict Verdict,
    string Summary,
    IReadOnlyList<Candidate> Candidates,
    string? Builtin,
    IReadOnlyList<string> Fixes,
    IReadOnlyList<string> Notes,
    string? ProposedUserPath);

public static class CommandResolution
{
    /// <summary>cmd.exe internal commands; they run before any file on PATH (measured with ver; list from cmd's documentation).</summary>
    private static readonly HashSet<string> CmdInternalCommands = new(StringComparer.OrdinalIgnoreCase)
    {
        "assoc", "break", "call", "cd", "chdir", "cls", "color", "copy", "date", "del", "dir", "dpath", "echo", "endlocal",
        "erase", "exit", "for", "ftype", "goto", "if", "keys", "md", "mkdir", "mklink", "move", "path", "pause", "popd",
        "prompt", "pushd", "rd", "rem", "ren", "rename", "rmdir", "set", "setlocal", "shift", "start", "time", "title",
        "type", "ver", "verify", "vol",
    };

    public static string ValidateCommand(string command)
    {
        command = command.Trim();
        if (command.Length is < 1 or > 128 || command.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '_' and not '-' and not '.') ||
            command.StartsWith('.') || command.EndsWith('.'))
            throw new ArgumentException("Enter a bare command name such as python or node, not a path or command line.");
        return command;
    }

    /// <summary>System PATH entries followed by user PATH entries, which is how Windows builds a new session's PATH.</summary>
    public static IReadOnlyList<PathEntry> NewSessionPath(string systemRaw, string userRaw)
    {
        var list = new List<PathEntry>();
        void Add(string raw, PathScope scope)
        {
            var parts = raw.Split(';');
            for (int i = 0; i < parts.Length; i++) if (parts[i].Trim().Length > 0) list.Add(new(parts[i], scope, i));
        }
        Add(systemRaw, PathScope.System);
        Add(userRaw, PathScope.User);
        return list.AsReadOnly();
    }

    public static IReadOnlyList<string> Extensions(string pathExt) =>
        pathExt.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim())
            .Where(x => x.Length is > 1 and <= 16 && x[0] == '.' && x[1..].All(char.IsAsciiLetterOrDigit))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    public static CommandDiagnosis Diagnose(
        string command,
        Shell shell,
        IReadOnlyList<PathEntry> path,
        string pathExt,
        string? currentDirectory,
        bool noDefaultCurrentDirectory,
        IReadOnlySet<string>? powerShellBuiltins,
        Func<string, string> expand,
        Func<string, FileKind> probe,
        string? observedPaste = null,
        string? userPathRaw = null)
    {
        command = ValidateCommand(command);
        var notes = new List<string>();
        var fixes = new List<string>();
        var extensions = Extensions(pathExt);
        if (extensions.Count == 0) throw new ArgumentException("PATHEXT has no usable extensions.");
        string? ext = Path.GetExtension(command);
        bool hasExt = !string.IsNullOrEmpty(ext);
        if (hasExt && !extensions.Contains(ext, StringComparer.OrdinalIgnoreCase) &&
            !(shell == Shell.WindowsPowerShell && string.Equals(ext, ".ps1", StringComparison.OrdinalIgnoreCase)))
            return Unknown(command, $"the name ends in '{ext}', which is not in PATHEXT; how the shell treats that is not verified here.", notes);

        // Built-in names win over every file: cmd's internal commands, PowerShell's aliases, functions and cmdlets.
        string? builtin = null;
        if (shell == Shell.Cmd && !hasExt && CmdInternalCommands.Contains(command)) builtin = command;
        if (shell == Shell.WindowsPowerShell)
        {
            if (powerShellBuiltins is null)
                return Unknown(command, "PowerShell's aliases, functions and cmdlets could not be listed, and one of them could run instead of a file.", notes);
            if (!hasExt && powerShellBuiltins.Contains(command)) builtin = command;
            notes.Add("Profile scripts can add aliases and functions; paste Get-Command -All output from the affected window to include them.");
        }

        // PowerShell also finds a file named exactly as typed, after .ps1 and PATHEXT (measured; it opens it with its association).
        var tryExt = hasExt ? new[] { "" } :
            shell == Shell.WindowsPowerShell ? new[] { ".ps1" }.Concat(extensions).Append("").ToArray() : extensions.ToArray();
        var ignoredFolders = new List<string>();
        var candidates = new List<Candidate>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int? firstUncheckedBeforeWinner = null;

        void ProbeDir(string dir, PathEntry? entry, bool cwd)
        {
            foreach (string e in tryExt)
            {
                string full;
                try { full = Path.GetFullPath(Path.Combine(dir, command + e.ToLowerInvariant())); }
                catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException) { return; }
                if (!seen.Add(full)) continue;
                var kind = probe(full);
                if (kind != FileKind.Missing) candidates.Add(new(full, entry, cwd, kind));
            }
        }

        if (shell == Shell.Cmd && !noDefaultCurrentDirectory)
        {
            if (currentDirectory is null) notes.Add("cmd.exe searches the current directory first; no working folder was given.");
            else ProbeDir(currentDirectory, null, true);
        }
        else if (shell == Shell.Cmd) notes.Add("NoDefaultCurrentDirectoryInExePath is set: cmd.exe skips the current directory.");

        foreach (var entry in path)
        {
            // Measured: cmd skips an entry with a leading or trailing space; PowerShell 5.1 skips a trailing space only.
            bool leading = entry.Raw.StartsWith(' '), trailing = entry.Raw.EndsWith(' ');
            if (trailing || (leading && shell == Shell.Cmd))
            {
                notes.Add($"Ignored by {Name(shell)} (space {(leading && trailing ? "around" : leading ? "before" : "after")} the entry): {entry.Raw}");
                try { if (Path.IsPathFullyQualified(entry.Raw.Trim())) ignoredFolders.Add(Path.GetFullPath(entry.Raw.Trim())); }
                catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException) { }
                continue;
            }
            string raw = entry.Raw.Trim();
            bool quoted = raw.Length >= 2 && raw[0] == '"' && raw[^1] == '"';
            if (raw.Contains('"') && !quoted) { Skip(entry, "contains a stray quote"); continue; }
            if (quoted)
            {
                if (shell == Shell.WindowsPowerShell) { notes.Add($"Ignored by PowerShell (quoted entry): {entry.Raw}"); continue; }
                raw = raw[1..^1];
            }
            string dir = expand(raw);
            if (dir.Contains('%')) { Skip(entry, "has an unresolved variable"); continue; }
            if (!Path.IsPathFullyQualified(dir))
            {
                if (currentDirectory is null) { Skip(entry, "is relative to an unknown working folder"); continue; }
                dir = Path.Combine(currentDirectory, dir);
            }
            if (dir.StartsWith(@"\\", StringComparison.Ordinal)) { Skip(entry, "is a network path (not probed)"); continue; }
            ProbeDir(dir, entry, false);
        }

        void Skip(PathEntry entry, string why)
        {
            notes.Add($"Not checked ({why}): {entry.Raw}");
            if (candidates.Count == 0) firstUncheckedBeforeWinner ??= entry.Index;
        }

        var observed = observedPaste is null ? [] : ParseObserved(observedPaste);
        string? proposal = null;

        if (builtin is not null && shell == Shell.Cmd)
        {
            fixes.Add($"Call the file explicitly, for example {command}.exe, or the full path of a candidate below.");
            notes.Add("where.exe does not know cmd.exe's internal commands, so it lists the file even though cmd.exe runs its own command (measured).");
            return new(CommandVerdict.ShellBuiltinWins,
                $"In Command Prompt, '{command}' is an internal command of cmd.exe. It runs instead of any file on PATH.",
                candidates.AsReadOnly(), builtin, fixes.AsReadOnly(), notes.AsReadOnly(), null);
        }
        if (builtin is not null)
        {
            fixes.Add($"Call the file explicitly, for example {command}.exe, or the full path of a candidate below.");
            fixes.Add($"If a profile created it: Remove-Item Alias:{command} (this session) or delete it from the profile.");
            return new(CommandVerdict.ShellBuiltinWins,
                $"In Windows PowerShell, '{command}' is a built-in alias, function or cmdlet. It runs instead of any file on PATH.",
                candidates.AsReadOnly(), builtin, fixes.AsReadOnly(), notes.AsReadOnly(), null);
        }

        if (firstUncheckedBeforeWinner is not null && candidates.Count > 0)
            return Unknown(command, "a PATH entry before the first match could not be checked, so it might hold an earlier match.", notes, candidates);

        // Compare with the window where the problem happens.
        if (observed.Count > 0)
        {
            var first = observed[0];
            if (shell == Shell.WindowsPowerShell && first.Kind is "Alias" or "Function" or "Cmdlet" or "Filter")
            {
                fixes.Add($"Call the file explicitly ({command}.exe) or remove the {first.Kind.ToLowerInvariant()} from your profile.");
                return new(CommandVerdict.ShellBuiltinWins,
                    $"The pasted window resolves '{command}' to a PowerShell {first.Kind.ToLowerInvariant()} ({first.Value}), not a file.",
                    candidates.AsReadOnly(), first.Value, fixes.AsReadOnly(), notes.AsReadOnly(), null);
            }
            if (shell == Shell.Cmd && first.Kind is not ("Path" or "NotFound")) throw new ArgumentException("The pasted text looks like PowerShell output. Choose Windows PowerShell.");
            var observedFiles = observed.Where(o => o.Kind is "Path" or "Application" or "ExternalScript").Select(o => o.Value).ToList();
            // where.exe ignores quoted PATH entries (measured), so compare against the candidates it can see.
            var comparable = shell == Shell.Cmd ? candidates.Where(c => c.Entry is null || !c.Entry.Raw.Trim().StartsWith('"')).ToList() : candidates;
            if (shell == Shell.Cmd && comparable.Count != candidates.Count)
                notes.Add("where.exe skips quoted PATH entries but cmd.exe runs them (measured); the quoted candidate is excluded from the comparison.");
            if (shell == Shell.Cmd)
            {
                // where.exe searches the working folder even when NoDefaultCurrentDirectoryInExePath is set, and it searches
                // entries with a trailing space that cmd.exe skips (both measured): such lines say nothing about cmd.exe.
                int before = observedFiles.Count;
                observedFiles.RemoveAll(o =>
                {
                    string? dir = Path.GetDirectoryName(o);
                    return dir is not null && (ignoredFolders.Contains(dir, StringComparer.OrdinalIgnoreCase) ||
                        (noDefaultCurrentDirectory && currentDirectory is not null && string.Equals(Path.TrimEndingDirectorySeparator(currentDirectory), dir, StringComparison.OrdinalIgnoreCase)));
                });
                if (observedFiles.Count != before)
                    notes.Add("Pasted where.exe lines from the working folder (NoDefaultCurrentDirectoryInExePath is set) or from an entry cmd.exe skips were left out of the comparison.");
            }
            string? predictedFirst = comparable.FirstOrDefault()?.FilePath;
            string? observedFirst = observedFiles.FirstOrDefault();
            // where.exe lists the matches inside one folder alphabetically, not in PATHEXT order (measured).
            if (shell == Shell.Cmd && observedFirst is not null && predictedFirst is not null &&
                !string.Equals(predictedFirst, observedFirst, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(Path.GetDirectoryName(predictedFirst), Path.GetDirectoryName(observedFirst), StringComparison.OrdinalIgnoreCase) &&
                comparable.Any(c => string.Equals(c.FilePath, observedFirst, StringComparison.OrdinalIgnoreCase)))
            {
                notes.Add($"where.exe lists {Path.GetFileName(observedFirst)} first because it sorts one folder's matches alphabetically; cmd.exe uses PATHEXT order and runs {Path.GetFileName(predictedFirst)}.");
                observedFirst = predictedFirst;
            }
            // where.exe found nothing, but a new session finds a file on PATH: the window predates a PATH change.
            var onPath = comparable.FirstOrDefault(c => !c.FromCurrentDirectory);
            if (shell == Shell.Cmd && first.Kind == "NotFound" && observedFirst is null && onPath is not null)
            {
                fixes.Add("Close and reopen the terminal. A terminal inside another app (VS Code, Windows Terminal tabs) inherits that app's environment from when it started: restart the app.");
                return new(CommandVerdict.StaleSession,
                    $"The pasted window finds no file named '{command}', but a new {Name(shell)} session finds {onPath.FilePath} (from the {onPath.Source}). The window started before that PATH change.",
                    candidates.AsReadOnly(), null, fixes.AsReadOnly(), notes.AsReadOnly(), null);
            }
            if (observedFirst is not null && !string.Equals(predictedFirst, observedFirst, StringComparison.OrdinalIgnoreCase))
            {
                var extra = observedFiles.Where(o => !candidates.Any(c => string.Equals(c.FilePath, o, StringComparison.OrdinalIgnoreCase))).ToList();
                string why = extra.Count > 0 ? $"It sees {string.Join(", ", extra)}, which a new session does not find." :
                    "It orders the same files differently from a new session.";
                fixes.Add("Close and reopen the terminal. A terminal inside another app (VS Code, Windows Terminal tabs) inherits that app's environment from when it started: restart the app.");
                fixes.Add("If it persists in new windows, a profile or startup script changes PATH; compare $env:Path (or echo %PATH%) with this report.");
                return new(CommandVerdict.StaleSession,
                    $"The pasted window runs {observedFirst}, but a new {Name(shell)} session {(predictedFirst is null ? $"finds no file named '{command}'" : "would run " + predictedFirst)}. {why}",
                    candidates.AsReadOnly(), null, fixes.AsReadOnly(), notes.AsReadOnly(), null);
            }
            if (observedFirst is not null) notes.Add("The pasted output agrees with the prediction for a new session.");
        }

        if (candidates.Count == 0)
        {
            if (firstUncheckedBeforeWinner is not null)
                return Unknown(command, "no file was found, but some PATH entries could not be checked.", notes);
            fixes.Add("Install the tool or add the folder that contains it to your user PATH, then open a new terminal.");
            return new(CommandVerdict.NotFound, $"No file named '{command}' is found by a new {Name(shell)} session.",
                candidates.AsReadOnly(), null, fixes.AsReadOnly(), notes.AsReadOnly(), null);
        }

        var winner = candidates[0];
        foreach (var other in candidates.Skip(1))
        {
            // Never propose promoting an app execution alias (for example the Store python stub) over a real file.
            if (other.Kind == FileKind.AppExecutionAlias) { notes.Add($"Shadowed app execution alias, no action needed: {other.FilePath}"); continue; }
            fixes.Add(FixFor(command, shell, winner, other, userPathRaw, ref proposal));
        }

        if (winner.Kind == FileKind.AppExecutionAlias)
        {
            fixes.Insert(0, "Turn off this alias in Settings > Apps > Advanced app settings > App execution aliases.");
            return new(CommandVerdict.AppExecutionAliasWins,
                $"'{command}' runs an app execution alias ({winner.FilePath}). For python this is usually the Microsoft Store installer stub, not an installed Python.",
                candidates.AsReadOnly(), null, fixes.AsReadOnly(), notes.AsReadOnly(), proposal);
        }
        string runs = "runs";
        if (!Path.HasExtension(winner.FilePath))
        {
            runs = "opens (with its file association, it does not run it)";
            notes.Add("Windows PowerShell opens a file without an extension with its associated app instead of running it (measured).");
        }
        return candidates.Count == 1
            ? new(CommandVerdict.Resolves, $"A new {Name(shell)} session {runs} {winner.FilePath} (from the {winner.Source}).",
                candidates.AsReadOnly(), null, fixes.AsReadOnly(), notes.AsReadOnly(), null)
            : new(CommandVerdict.ShadowedDuplicate,
                $"{candidates.Count} files match. A new {Name(shell)} session {runs} {winner.FilePath} (from the {winner.Source}); the others are shadowed.",
                candidates.AsReadOnly(), null, fixes.AsReadOnly(), notes.AsReadOnly(), proposal);
    }

    private static string FixFor(string command, Shell shell, Candidate winner, Candidate other, string? userPathRaw, ref string? proposal)
    {
        string target = $"To run {other.FilePath} instead: ";
        if (other.FromCurrentDirectory) return target + "it is in the working folder; cmd.exe already prefers it unless an earlier rule applies.";
        if (winner.FromCurrentDirectory)
            return target + $"a file with this name in the working folder runs first in cmd.exe; rename or move it, or run from another folder.";
        if (string.Equals(Path.GetDirectoryName(winner.FilePath), Path.GetDirectoryName(other.FilePath), StringComparison.OrdinalIgnoreCase))
            return target + $"it is in the same folder, so extension order decides ({(shell == Shell.WindowsPowerShell ? ".ps1 first, then PATHEXT" : "PATHEXT")}); type the full name {Path.GetFileName(other.FilePath)}.";
        if (other.Entry!.Scope == PathScope.System)
            return target + "both folders are in the system PATH; reordering it needs administrator rights. Call the full path instead.";
        if (winner.Entry!.Scope == PathScope.System)
            return target + "the current winner comes from the system PATH, which Windows places before every user PATH entry. A user-only change cannot make it win; call the full path, or ask an administrator to change the system PATH.";
        string move = $"move user PATH entry '{other.Entry.Raw}' before '{winner.Entry.Raw}'.";
        var parts = userPathRaw?.Split(';').ToList();
        int from = other.Entry.Index, to = winner.Entry.Index;
        if (proposal is not null || parts is null || from >= parts.Count || to >= parts.Count || from <= to) return target + move;
        parts.RemoveAt(from);
        parts.Insert(to, other.Entry.Raw);
        proposal = string.Join(';', parts);
        return target + move + " The proposed user Path below does exactly this and keeps every other entry's raw, unexpanded text.";
    }

    private static CommandDiagnosis Unknown(string command, string why, List<string> notes, List<Candidate>? candidates = null) =>
        new(CommandVerdict.Unknown, $"Cannot say which '{command}' runs: {why}", (candidates ?? []).AsReadOnly(), null,
            new[] { "Check in the affected window: where.exe (Command Prompt) or Get-Command -All (PowerShell), then paste the output here." },
            notes.AsReadOnly(), null);

    /// <summary>Parses one name per line, as printed by the fixed built-in listing command the app runs in a no-profile PowerShell.</summary>
    public static IReadOnlySet<string> ParseBuiltins(string output) =>
        output.Split('\n').Select(x => x.Trim()).Where(x => x.Length is > 0 and <= 128 && !x.Contains(' '))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static string Name(Shell shell) => shell == Shell.Cmd ? "Command Prompt" : "Windows PowerShell";

    private static readonly string[] Kinds = ["Alias", "Function", "Cmdlet", "Filter", "Application", "ExternalScript", "Configuration", "Workflow"];

    /// <summary>Parses where.exe output, Get-Command -All table output, or a list of paths. Unrecognised lines are ignored.</summary>
    public static IReadOnlyList<ObservedItem> ParseObserved(string text)
    {
        if (text.Length > 64_000) throw new ArgumentException("Pasted text is too long.");
        var items = new List<ObservedItem>();
        foreach (string rawLine in text.Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith("---", StringComparison.Ordinal) || line.StartsWith("CommandType", StringComparison.OrdinalIgnoreCase)) continue;
            if (IsFullPath(line)) { items.Add(new("Path", line)); continue; }
            // English where.exe message; other display languages fall back to "no recognised lines".
            if (line.StartsWith("INFO: Could not find files", StringComparison.OrdinalIgnoreCase)) { items.Add(new("NotFound", "")); continue; }
            string kind = Kinds.FirstOrDefault(k => line.StartsWith(k + " ", StringComparison.OrdinalIgnoreCase)) ?? "";
            if (kind.Length == 0) continue;
            string rest = line[kind.Length..].Trim();
            if (kind is "Application" or "ExternalScript")
            {
                int at = FindPathStart(rest);
                if (at >= 0) items.Add(new(kind, rest[at..].Trim()));
            }
            else items.Add(new(kind, rest.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? rest));
        }
        return items.AsReadOnly();
    }

    private static bool IsFullPath(string s) => s.Length > 3 && char.IsAsciiLetter(s[0]) && s[1] == ':' && s[2] == '\\';

    private static int FindPathStart(string s)
    {
        for (int i = 0; i + 2 < s.Length; i++)
            if ((i == 0 || s[i - 1] == ' ') && char.IsAsciiLetter(s[i]) && s[i + 1] == ':' && s[i + 2] == '\\') return i;
        return -1;
    }

    public static string Report(CommandDiagnosis d, string command, Shell shell, DateTimeOffset at)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Command Doctor report: '{command}' in a new {Name(shell)} session");
        sb.AppendLine($"Observed {at:yyyy-MM-dd HH:mm:ss zzz}. Nothing was run and nothing was changed.");
        sb.AppendLine();
        sb.AppendLine($"Verdict: {d.Verdict}");
        sb.AppendLine(d.Summary);
        if (d.Candidates.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Search order:");
            for (int i = 0; i < d.Candidates.Count; i++)
                sb.AppendLine($"  {i + 1}. {d.Candidates[i].FilePath}{(d.Candidates[i].Kind == FileKind.AppExecutionAlias ? " (app execution alias)" : "")} [{d.Candidates[i].Source}]");
        }
        if (d.Fixes.Count > 0) { sb.AppendLine(); sb.AppendLine("What would fix it:"); foreach (var f in d.Fixes) sb.AppendLine("  - " + f); }
        if (d.ProposedUserPath is not null) { sb.AppendLine(); sb.AppendLine("Proposed user Path (not applied):"); sb.AppendLine("  " + d.ProposedUserPath); }
        if (d.Notes.Count > 0) { sb.AppendLine(); sb.AppendLine("Limits and notes:"); foreach (var n in d.Notes) sb.AppendLine("  - " + n); }
        return sb.ToString();
    }
}
