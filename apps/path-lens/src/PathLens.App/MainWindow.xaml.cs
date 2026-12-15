using Microsoft.UI.Xaml;
using Microsoft.Win32;
using PathLens.Core;
using Windows.ApplicationModel.DataTransfer;

namespace PathLens.App;

public sealed partial class MainWindow : Window
{
    private string? proposal;
    public MainWindow() => InitializeComponent();

    private static string ReadPath(RegistryKey hive, string keyName)
    {
        using var key = hive.OpenSubKey(keyName, writable: false);
        return key?.GetValue("Path", "", RegistryValueOptions.DoNotExpandEnvironmentNames) as string ?? "";
    }

    private void RefreshClicked(object sender, RoutedEventArgs e)
    {
        proposal = null;
        Copy.IsEnabled = false;
        UserPath.Text = MachinePath.Text = "";
        try
        {
            var user = PathAnalyzer.Analyze(ReadPath(Registry.CurrentUser, "Environment"));
            string machine = ReadPath(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Session Manager\Environment");
            proposal = user.Proposed;
            UserPath.Text = string.Join(Environment.NewLine, user.Lines);
            MachinePath.Text = machine;
            Summary.Text = $"{user.Entries} user entries · {user.DuplicateEntries} duplicates · {user.EmptyEntries} empty. Copy returns the semicolon-separated proposal; review before using.";
            Status.Text = "Read only. Nothing changed.";
            Copy.IsEnabled = proposal.Length > 0;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            Summary.Text = "Unable to read PATH.";
            Status.Text = ex.Message;
        }
    }

    private string? fix;

    private async void DiagnoseClicked(object sender, RoutedEventArgs e)
    {
        Diagnose.IsEnabled = false;
        CopyFix.IsEnabled = false;
        fix = null;
        CommandReport.Text = "";
        try
        {
            string command = Command.Text.Trim();
            var shell = Shell.SelectedIndex == 1 ? ShellKind.WindowsPowerShell : ShellKind.Cmd;
            string folder = Folder.Text.Trim();
            if (folder.Length == 0) Folder.Text = folder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string pasted = ShellPath.Text.Trim();
            string systemRaw = ReadPath(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Session Manager\Environment");
            string userRaw = ReadPath(Registry.CurrentUser, "Environment");
            string pathExt = Environment.GetEnvironmentVariable("PATHEXT") ?? ".COM;.EXE;.BAT;.CMD";
            string? proposed = null;
            var lines = await Task.Run(() =>
            {
                string system = Environment.ExpandEnvironmentVariables(systemRaw), user = Environment.ExpandEnvironmentVariables(userRaw);
                // Measured: a new process gets the system PATH followed by the user PATH.
                string newShell = system.TrimEnd(';') + ";" + user;
                var report = new List<string>();
                var now = CommandResolver.Resolve(shell, command, pasted.Length > 0 ? pasted : newShell, pathExt, folder, IsLocalFile);
                report.Add(pasted.Length > 0 ? "In the shell whose PATH you pasted:" : "In a new terminal:");
                report.AddRange(now.Reasons);
                report.AddRange(CommandResolver.Explain(now, system, user));
                if (pasted.Length > 0)
                {
                    var (added, removed) = CommandResolver.CompareSessions(pasted, newShell);
                    var fresh = CommandResolver.Resolve(shell, command, newShell, pathExt, folder, IsLocalFile);
                    if (added.Count > 0 || removed.Count > 0)
                    {
                        report.Add("");
                        report.Add($"This shell's PATH is out of date: {added.Count} folders were added and {removed.Count} removed since it started. A new terminal gets the current PATH.");
                        report.AddRange(added.Take(5).Select(a => "  added: " + a));
                        report.AddRange(removed.Take(5).Select(r => "  removed: " + r));
                    }
                    if (fresh.Kind != now.Kind || !string.Equals(fresh.Winner, now.Winner, StringComparison.OrdinalIgnoreCase))
                        report.Add($"In a new terminal, {fresh.Winner ?? "nothing"} would run instead. Close and reopen the terminal (and the editor that started it).");
                }
                if (now.Kind == WinnerKind.Program && now.Candidates.Count > 1 && now.Candidates[0].Folder.EndsWith(@"\Microsoft\WindowsApps", StringComparison.OrdinalIgnoreCase))
                {
                    var installed = now.Candidates[1];
                    proposed = CommandResolver.ProposeUserPath(userRaw, installed.Folder, now.Candidates[0].Folder, Environment.ExpandEnvironmentVariables);
                    if (proposed is not null) report.Add($"Fix available: copy a user PATH that puts {installed.Folder} before the Store alias folder. Nothing is changed until you apply it yourself.");
                }
                if (now.Limits.Count > 0) { report.Add(""); report.Add("Limits:"); report.AddRange(now.Limits.Select(l => "  " + l)); }
                return report;
            });
            fix = proposed;
            CommandReport.Text = string.Join(Environment.NewLine, lines);
            CopyFix.IsEnabled = fix is not null;
            Status.Text = "No command was run and nothing was changed.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException)
        { Status.Text = ex.Message; }
        finally { Diagnose.IsEnabled = true; }
    }

    // Fixed local drives only: never probe network or removable drives.
    private static bool IsLocalFile(string candidate)
    {
        try
        {
            string? root = Path.GetPathRoot(candidate);
            return root is not null && new DriveInfo(root).DriveType == DriveType.Fixed && File.Exists(candidate);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
    }

    private void CopyFixClicked(object sender, RoutedEventArgs e)
    {
        if (fix is null) return;
        try
        {
            var data = new DataPackage();
            data.SetText(fix);
            Clipboard.SetContent(data);
            Status.Text = "User PATH fix copied. Your environment is unchanged; review it before applying, and keep your current value to undo.";
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException)
        { Status.Text = ex.Message; }
    }
    private void CopyClicked(object sender, RoutedEventArgs e)
    {
        if (proposal is null) return;
        try
        {
            var data = new DataPackage();
            data.SetText(proposal);
            Clipboard.SetContent(data);
            Status.Text = "Proposal copied. Environment remains unchanged.";
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException)
        { Status.Text = ex.Message; }
    }
}
