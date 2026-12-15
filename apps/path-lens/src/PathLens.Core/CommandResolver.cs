namespace PathLens.Core;

public enum ShellKind { Cmd, WindowsPowerShell }

public enum WinnerKind { Program, CmdBuiltin, PowerShellAlias, PowerShellFunction, NotFound }

/// <summary>A program file found while searching, with where it was found.</summary>
public sealed record Candidate(string File, string Folder, int PathEntry)
{
    /// <summary>True when found in the current folder by cmd's implicit current-folder search.</summary>
    public bool CurrentFolder => PathEntry < 0;
}

/// <summary>What a shell is predicted to run for a typed command, why, and what could change it.</summary>
public sealed record ShellResolution(
    WinnerKind Kind, string? Winner, IReadOnlyList<Candidate> Candidates, IReadOnlyList<string> Reasons, IReadOnlyList<string> Limits);

/// <summary>
/// Predicts how cmd.exe and Windows PowerShell 5.1 resolve a typed command, from an environment snapshot,
/// without running anything. Each rule was measured on Windows 11 26200 with marker programs (see PRODUCT.md):
/// <list type="bullet">
/// <item>cmd: internal commands first; then the current folder; then PATH. Quoted PATH entries are unquoted.</item>
/// <item>PowerShell: aliases, then functions, then PATH only (never the current folder); within a folder a .ps1
/// script comes before PATHEXT programs. Quoted PATH entries are ignored.</item>
/// <item>Both: relative entries are relative to the current folder; entries with an unexpanded %VAR% are
/// ignored; within a folder PATHEXT order decides; a folder named like the program is not a match.</item>
/// </list>
/// </summary>
public static class CommandResolver
{
    /// <summary>cmd.exe internal commands (cmd /? and Microsoft Learn "Windows commands"); never resolved on PATH.</summary>
    public static readonly IReadOnlySet<string> CmdBuiltins = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "assoc", "break", "call", "cd", "chdir", "cls", "color", "copy", "date", "del", "dir", "dpath", "echo", "endlocal",
        "erase", "exit", "for", "ftype", "goto", "if", "keys", "md", "mkdir", "mklink", "move", "path", "pause", "popd",
        "prompt", "pushd", "rd", "rem", "ren", "rename", "rmdir", "set", "setlocal", "shift", "start", "time", "title",
        "type", "ver", "verify", "vol",
    };

    private const int MaxPathLength = 128_000;

    public static ShellResolution Resolve(ShellKind shell, string command, string path, string pathExt, string currentFolder, Func<string, bool> isFile)
    {
        ArgumentNullException.ThrowIfNull(isFile);
        command = command.Trim();
        if (command.Length is < 1 or > 128 || command.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '_' and not '-' and not '.' and not ':' and not '\\') ||
            command.Contains("..\\", StringComparison.Ordinal) || command.StartsWith('\\') || (command.Contains('\\') && command != "cd\\"))
            throw new ArgumentException("Enter a command name as you type it in the shell, not a path or a command line.");
        if (path.Length > MaxPathLength || pathExt.Length > 4096) throw new ArgumentException("Environment snapshot exceeds supported size.");
        if (!Path.IsPathFullyQualified(currentFolder)) throw new ArgumentException("The current folder must be a full path.");

        var reasons = new List<string>();
        var limits = new List<string>();
        bool hasExtension = Path.HasExtension(command) && !command.EndsWith(':');

        if (shell == ShellKind.Cmd && !hasExtension && CmdBuiltins.Contains(command))
        {
            var shadowed = Search(shell, command, path, pathExt, currentFolder, isFile, limits);
            reasons.Add($"\"{command}\" is built into cmd, so no program runs." +
                (shadowed.Count > 0 ? $" {shadowed[0].File} is never used unless you type its full name, such as {Path.GetFileName(shadowed[0].File)}." : ""));
            limits.Add("A doskey macro or an AutoRun command in this cmd window could change this; they are not visible from outside the window.");
            return new(WinnerKind.CmdBuiltin, command, shadowed, reasons, limits);
        }
        if (shell == ShellKind.WindowsPowerShell)
        {
            limits.Add("Aliases and functions from your PowerShell profile or loaded modules are not visible from outside the session. To check, run Get-Command <name> -All in that session.");
            if (WindowsPowerShellBuiltins.Aliases.TryGetValue(command, out string? target))
            {
                var shadowed = Search(shell, command, path, pathExt, currentFolder, isFile, limits);
                reasons.Add($"\"{command}\" is a built-in PowerShell alias for {target}, so no program runs." +
                    (shadowed.Count > 0 ? $" To run {shadowed[0].File}, type {Path.GetFileName(shadowed[0].File)} or its full path." : ""));
                return new(WinnerKind.PowerShellAlias, target, shadowed, reasons, limits);
            }
            if (WindowsPowerShellBuiltins.Functions.Contains(command))
            {
                var shadowed = Search(shell, command, path, pathExt, currentFolder, isFile, limits);
                reasons.Add($"\"{command}\" is a built-in PowerShell function, so it runs before any program." +
                    (shadowed.Count > 0 ? $" To run {shadowed[0].File}, type {Path.GetFileName(shadowed[0].File)} or its full path." : ""));
                return new(WinnerKind.PowerShellFunction, command, shadowed, reasons, limits);
            }
        }

        var candidates = Search(shell, command, path, pathExt, currentFolder, isFile, limits);
        if (candidates.Count == 0)
        {
            if (shell == ShellKind.WindowsPowerShell && !hasExtension && FindIn(currentFolder, command, ShellKind.WindowsPowerShell, pathExt, isFile) is { } local)
                reasons.Add($"Not found on PATH. {local} is in the current folder, but PowerShell never runs programs from the current folder: type .\\{Path.GetFileName(local)}.");
            else reasons.Add($"No program named \"{command}\" was found on PATH" + (shell == ShellKind.Cmd ? " or in the current folder." : "."));
            if (shell == ShellKind.WindowsPowerShell && !command.Contains('-'))
                limits.Add($"When nothing else matches, PowerShell also tries the cmdlet Get-{command}.");
            return new(WinnerKind.NotFound, null, candidates, reasons, limits);
        }

        var winner = candidates[0];
        reasons.Add(winner.CurrentFolder
            ? $"cmd runs {winner.File}: cmd looks in the current folder before PATH (PowerShell does not)."
            : $"{(shell == ShellKind.Cmd ? "cmd" : "PowerShell")} runs {winner.File}: the first match, in PATH entry {winner.PathEntry + 1} ({winner.Folder}).");
        foreach (var other in candidates.Skip(1))
        {
            if (other.Folder.Equals(winner.Folder, StringComparison.OrdinalIgnoreCase))
                reasons.Add(shell == ShellKind.WindowsPowerShell && Path.GetExtension(winner.File).Equals(".ps1", StringComparison.OrdinalIgnoreCase)
                    ? $"Not run: {other.File}. In the same folder, PowerShell runs a .ps1 script before programs."
                    : $"Not run: {other.File}. In the same folder, PATHEXT order ({ExtensionOrder(pathExt)}) puts {Path.GetExtension(winner.File)} first.");
            else
                reasons.Add($"Not run: {other.File} ({(other.CurrentFolder ? "current folder" : $"PATH entry {other.PathEntry + 1}")}).");
        }
        return new(WinnerKind.Program, winner.File, candidates, reasons, limits);
    }

    private static string ExtensionOrder(string pathExt) => string.Join(" ", Extensions(pathExt).Take(4)) + (Extensions(pathExt).Count > 4 ? " …" : "");

    private static IReadOnlyList<string> Extensions(string pathExt) =>
        pathExt.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Where(x => x.Length is > 1 and <= 16 && x[0] == '.' && x[1..].All(char.IsAsciiLetterOrDigit))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    private static string[] Names(string command, ShellKind shell, string pathExt)
    {
        if (Path.HasExtension(command)) return [command];
        var names = Extensions(pathExt).Select(e => command + e);
        return (shell == ShellKind.WindowsPowerShell ? names.Prepend(command + ".ps1") : names).ToArray();
    }

    private static string? FindIn(string folder, string command, ShellKind shell, string pathExt, Func<string, bool> isFile)
    {
        foreach (string name in Names(command, shell, pathExt))
        {
            string candidate;
            try { candidate = Path.GetFullPath(Path.Combine(folder, name)); }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return null; }
            if (isFile(candidate)) return candidate;
        }
        return null;
    }

    private static List<Candidate> Search(ShellKind shell, string command, string path, string pathExt, string currentFolder, Func<string, bool> isFile, List<string> limits)
    {
        var found = new List<Candidate>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(string folder, int entry)
        {
            foreach (string name in Names(command, shell, pathExt))
            {
                string candidate;
                try { candidate = Path.GetFullPath(Path.Combine(folder, name)); }
                catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return; }
                if (seen.Add(candidate) && isFile(candidate)) found.Add(new(candidate, Path.GetDirectoryName(candidate)!, entry));
            }
        }
        if (shell == ShellKind.Cmd) Add(currentFolder, -1);
        string[] entries = path.Split(';');
        for (int i = 0; i < entries.Length; i++)
        {
            string entry = entries[i];
            if (string.IsNullOrWhiteSpace(entry)) continue;
            if (entry.Contains('%'))
            {
                limits.Add($"PATH entry {i + 1} ({entry}) contains an unexpanded variable; both shells skip it.");
                continue;
            }
            if (entry.Contains('"'))
            {
                if (shell == ShellKind.WindowsPowerShell) { limits.Add($"PATH entry {i + 1} is quoted; PowerShell skips quoted entries (cmd uses them)."); continue; }
                if (entry.Length > 2 && entry[0] == '"' && entry[^1] == '"') entry = entry[1..^1];
                else { limits.Add($"PATH entry {i + 1} has unbalanced quotes and was not checked."); continue; }
            }
            if (entry.StartsWith(@"\\", StringComparison.Ordinal) || entry.StartsWith("//", StringComparison.Ordinal))
            {
                limits.Add($"PATH entry {i + 1} is a network folder and was not checked; a program there would win over later entries.");
                continue;
            }
            string folder;
            try { folder = Path.IsPathFullyQualified(entry) ? entry : Path.GetFullPath(Path.Combine(currentFolder, entry)); }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { limits.Add($"PATH entry {i + 1} is not a valid folder."); continue; }
            if (!Path.IsPathFullyQualified(entry)) limits.Add($"PATH entry {i + 1} ({entry}) is relative, so it depends on the current folder.");
            Add(folder, i);
        }
        return found;
    }

    /// <summary>
    /// Compares the PATH of an open shell with the PATH a new shell would get. Folders listed only in the new
    /// PATH were added after the shell started (a "stale" shell): opening a new terminal picks them up.
    /// </summary>
    public static (IReadOnlyList<string> AddedSince, IReadOnlyList<string> RemovedSince) CompareSessions(string shellPath, string newShellPath)
    {
        static string Norm(string e) => Path.TrimEndingDirectorySeparator(e.Trim().Trim('"').Replace('/', '\\'));
        static List<string> Entries(string p) => p.Split(';').Select(Norm).Where(e => e.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var shell = Entries(shellPath); var fresh = Entries(newShellPath);
        var shellSet = new HashSet<string>(shell, StringComparer.OrdinalIgnoreCase);
        var freshSet = new HashSet<string>(fresh, StringComparer.OrdinalIgnoreCase);
        return (fresh.Where(e => !shellSet.Contains(e)).ToList(), shell.Where(e => !freshSet.Contains(e)).ToList());
    }

    /// <summary>Notes that explain a result in terms of where its folders come from (system or user PATH, Store aliases).</summary>
    public static IReadOnlyList<string> Explain(ShellResolution result, string systemPath, string userPath)
    {
        var notes = new List<string>();
        if (result.Kind != WinnerKind.Program || result.Winner is null) return notes;
        static bool In(string folder, string path) => path.Split(';').Any(e => e.Trim().Trim('"').Replace('/', '\\').TrimEnd('\\').Equals(folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase));
        var winner = result.Candidates[0];
        if (winner.Folder.EndsWith(@"\Microsoft\WindowsApps", StringComparison.OrdinalIgnoreCase))
            notes.Add($"{Path.GetFileName(winner.File)} in {winner.Folder} is an App Execution Alias: a Store link, not the program itself. If it opens the Microsoft Store, turn it off in Settings > Apps > Advanced app settings > App execution aliases, or put your installed copy's folder before it in the user PATH.");
        var userLater = result.Candidates.Skip(1).FirstOrDefault(c => !c.CurrentFolder && In(c.Folder, userPath) && !In(c.Folder, systemPath));
        if (userLater is not null && In(winner.Folder, systemPath))
            notes.Add($"{winner.File} is in the system PATH, which always comes before the user PATH. Reordering your user PATH cannot make {userLater.File} win; change the system PATH (needs an administrator) or type the full path.");
        return notes;
    }

    /// <summary>
    /// A copy-only proposal for the user PATH that moves <paramref name="moveFolder"/> just before
    /// <paramref name="beforeFolder"/>, keeping every other entry and its spelling. Null when either folder is not
    /// in the user PATH. Nothing is written.
    /// </summary>
    public static string? ProposeUserPath(string userPath, string moveFolder, string beforeFolder, Func<string, string> expand)
    {
        var entries = userPath.Split(';').ToList();
        int Find(string folder) => entries.FindIndex(e => e.Length > 0 &&
            Path.TrimEndingDirectorySeparator(expand(e.Trim().Trim('"')).Replace('/', '\\')).Equals(Path.TrimEndingDirectorySeparator(folder), StringComparison.OrdinalIgnoreCase));
        int move = Find(moveFolder), before = Find(beforeFolder);
        if (move < 0 || before < 0 || move < before) return null;
        string entry = entries[move];
        entries.RemoveAt(move);
        entries.Insert(before, entry);
        return string.Join(';', entries);
    }
}
