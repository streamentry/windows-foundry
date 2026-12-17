namespace PathLens.Core;

/// <summary>
/// What a running terminal sees, pasted by the user from a one-line command the app gives them. Nothing is read from
/// other processes, and the pasted text is parsed as data only.
/// </summary>
public sealed record SessionReport(ShellKind Shell, string? CurrentFolder, string Path, string PathExt, bool SkipCurrentFolder,
    IReadOnlyList<string> ShellCommands, IReadOnlyList<string> ObservedFiles)
{
    public const int MaxChars = 256_000;
    private const string Marker = "CDR1";

    /// <summary>The command the user runs in cmd. It uses <c>set PATH</c> because echoing %PATH% inside parentheses breaks
    /// on folders such as "Program Files (x86)".</summary>
    public static string CmdCommand() =>
        $"(echo {Marker} cmd& cd& set PATH& if defined NoDefaultCurrentDirectoryInExePath echo NODEFCWD) | clip";

    /// <summary>The command the user runs in PowerShell. The name is validated, so it cannot carry extra commands.</summary>
    public static string PowerShellCommand(string command)
    {
        CommandResolver.ValidateName(command);
        return "& { '" + Marker + " powershell'; 'CWD ' + $PWD.ProviderPath; 'PATH ' + $env:PATH; 'PATHEXT ' + $env:PATHEXT; " +
            "Get-Command '" + command + "' -All -ErrorAction SilentlyContinue | ForEach-Object { 'HIT ' + $_.CommandType + ' ' + " +
            "$(if ($_.CommandType -in 'Application','ExternalScript') { $_.Source } else { $_.Name }) } } | Set-Clipboard";
    }

    public static SessionReport? TryParse(string text)
    {
        if (text.Length is 0 or > MaxChars) return null;
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').Select(x => x.TrimEnd()).Where(x => x.Length > 0).ToArray();
        if (lines.Length == 0) return null;
        ShellKind shell;
        if (lines[0].Equals(Marker + " cmd", StringComparison.OrdinalIgnoreCase)) shell = ShellKind.Cmd;
        else if (lines[0].Equals(Marker + " powershell", StringComparison.OrdinalIgnoreCase)) shell = ShellKind.PowerShell;
        else return null;
        string? cwd = null, path = null, pathExt = null;
        bool skip = false;
        var commands = new List<string>();
        var files = new List<string>();
        foreach (string line in lines.Skip(1))
        {
            if (shell == ShellKind.Cmd)
            {
                if (line.StartsWith("Path=", StringComparison.OrdinalIgnoreCase)) path = line[5..];
                else if (line.StartsWith("PATHEXT=", StringComparison.OrdinalIgnoreCase)) pathExt = line[8..];
                else if (line.Equals("NODEFCWD", StringComparison.Ordinal)) skip = true;
                else if (cwd is null && !line.Contains('=') && System.IO.Path.IsPathFullyQualified(line)) cwd = line;
                continue;
            }
            if (line.StartsWith("CWD ", StringComparison.Ordinal)) cwd = line[4..];
            else if (line.StartsWith("PATH ", StringComparison.Ordinal)) path = line[5..];
            else if (line.StartsWith("PATHEXT ", StringComparison.Ordinal)) pathExt = line[8..];
            else if (line.StartsWith("HIT ", StringComparison.Ordinal))
            {
                string[] parts = line[4..].Split(' ', 2);
                if (parts.Length != 2) continue;
                if (parts[0] is "Application" or "ExternalScript") files.Add(parts[1]);
                else if (commands.Count < CommandResolver.MaxHits) commands.Add(parts[0] + " " + parts[1]);
            }
        }
        if (path is null || pathExt is null) return null;
        if (cwd is not null && !System.IO.Path.IsPathFullyQualified(cwd)) cwd = null;
        return new(shell, cwd, path, pathExt, skip, commands.AsReadOnly(), files.AsReadOnly());
    }

    public ResolveInput ToInput(string command) =>
        new(command, Shell, CommandResolver.Split(Path, EntryScope.Session), PathExt, CurrentFolder, SkipCurrentFolder,
            Shell == ShellKind.PowerShell ? ShellCommands : null);
}
