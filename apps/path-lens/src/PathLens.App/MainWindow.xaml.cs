using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.Win32;
using PathLens.Core;
using Windows.ApplicationModel.DataTransfer;

namespace PathLens.App;

public sealed partial class MainWindow : Window
{
    private const string MachineEnvKey = @"SYSTEM\CurrentControlSet\Control\Session Manager\Environment";
    private string? proposal;
    private string? commandProposal;
    private string? lastReport;
    private Task<IReadOnlySet<string>?>? builtins;

    public MainWindow()
    {
        InitializeComponent();
        Foundry.UsageStatistics.Bind(ShareUsageToggle);
        WorkingFolder.Text = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    }

    private static string ReadValue(RegistryKey hive, string keyName, string name)
    {
        using var key = hive.OpenSubKey(keyName, writable: false);
        return key?.GetValue(name, "", RegistryValueOptions.DoNotExpandEnvironmentNames) as string ?? "";
    }

    private static string ReadPath(RegistryKey hive, string keyName) => ReadValue(hive, keyName, "Path");

    /// <summary>Lists aliases, functions and cmdlets of a no-profile Windows PowerShell with a fixed command. No user input is passed.</summary>
    private static IReadOnlySet<string>? ListPowerShellBuiltins()
    {
        try
        {
            string exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\powershell.exe");
            var psi = new ProcessStartInfo(exe, "-NoProfile -NonInteractive -Command \"Get-Alias | ForEach-Object Name; Get-Command -CommandType Function,Cmdlet | ForEach-Object Name\"")
            { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
            using var p = Process.Start(psi);
            if (p is null) return null;
            var read = p.StandardOutput.ReadToEndAsync();
            if (!p.WaitForExit(60_000)) { p.Kill(); return null; }
            var set = CommandResolution.ParseBuiltins(read.Result);
            return p.ExitCode == 0 && set.Count > 0 ? set : null;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException) { return null; }
    }

    private static FileKind Probe(string candidate)
    {
        // Local fixed drives only; never probe network or removable media.
        try
        {
            string? root = Path.GetPathRoot(candidate);
            if (root is null || new DriveInfo(root).DriveType != DriveType.Fixed) return FileKind.Missing;
            var info = new FileInfo(candidate);
            if (!info.Exists) return FileKind.Missing;
            bool alias = info.Attributes.HasFlag(FileAttributes.ReparsePoint) &&
                (info.DirectoryName ?? "").EndsWith(@"\Microsoft\WindowsApps", StringComparison.OrdinalIgnoreCase);
            return alias ? FileKind.AppExecutionAlias : FileKind.File;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return FileKind.Missing; }
    }

    private void CommandKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter && Diagnose.IsEnabled) { e.Handled = true; DiagnoseClicked(sender, e); }
    }

    private async void DiagnoseClicked(object sender, RoutedEventArgs e)
    {
        Diagnose.IsEnabled = false;
        CopyReport.IsEnabled = CopyProposal.IsEnabled = false;
        lastReport = commandProposal = null;
        CommandReport.Text = "";
        try
        {
            string command = CommandResolution.ValidateCommand(Command.Text);
            var shell = ShellChoice.SelectedIndex == 1 ? Shell.WindowsPowerShell : Shell.Cmd;
            string folder = WorkingFolder.Text.Trim();
            string? cwd = folder.Length > 0 && Path.IsPathFullyQualified(folder) && Directory.Exists(folder) ? folder : null;
            string pasted = Observed.Text;
            IReadOnlySet<string>? names = null;
            if (shell == Shell.WindowsPowerShell)
            {
                Status.Text = "Listing PowerShell aliases, functions and cmdlets…";
                builtins ??= Task.Run(ListPowerShellBuiltins);
                names = await builtins;
                if (names is null) builtins = null; // allow a retry
            }
            var clock = Stopwatch.StartNew();
            var d = await Task.Run(() =>
            {
                string sys = ReadPath(Registry.LocalMachine, MachineEnvKey);
                string user = ReadPath(Registry.CurrentUser, "Environment");
                string pathExt = Environment.ExpandEnvironmentVariables(ReadValue(Registry.LocalMachine, MachineEnvKey, "PATHEXT"));
                if (pathExt.Length == 0) pathExt = ".COM;.EXE;.BAT;.CMD";
                bool noDefault = ReadValue(Registry.CurrentUser, "Environment", "NoDefaultCurrentDirectoryInExePath").Length > 0 ||
                                 ReadValue(Registry.LocalMachine, MachineEnvKey, "NoDefaultCurrentDirectoryInExePath").Length > 0;
                return CommandResolution.Diagnose(command, shell, CommandResolution.NewSessionPath(sys, user), pathExt, cwd, noDefault,
                    names, Environment.ExpandEnvironmentVariables, Probe, string.IsNullOrWhiteSpace(pasted) ? null : pasted, user);
            });
            lastReport = CommandResolution.Report(d, command, shell, DateTimeOffset.Now);
            commandProposal = d.ProposedUserPath;
            CommandReport.Text = lastReport;
            CopyReport.IsEnabled = true;
            CopyProposal.IsEnabled = commandProposal is not null;
            Status.Text = $"{d.Verdict} ({clock.ElapsedMilliseconds} ms). Nothing was run and nothing was changed.";
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or System.Security.SecurityException)
        { Status.Text = ex.Message; }
        finally { Diagnose.IsEnabled = true; }
    }

    private void RefreshClicked(object sender, RoutedEventArgs e)
    {
        proposal = null;
        Copy.IsEnabled = false;
        UserPath.Text = MachinePath.Text = "";
        try
        {
            var user = PathAnalyzer.Analyze(ReadPath(Registry.CurrentUser, "Environment"));
            string machine = ReadPath(Registry.LocalMachine, MachineEnvKey);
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

    private void CopyText(string? text, string done)
    {
        if (text is null) return;
        try
        {
            var data = new DataPackage();
            data.SetText(text);
            Clipboard.SetContent(data);
            Status.Text = done;
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException)
        { Status.Text = ex.Message; }
    }

    private void CopyClicked(object sender, RoutedEventArgs e) => CopyText(proposal, "Proposal copied. Environment remains unchanged.");
    private void CopyReportClicked(object sender, RoutedEventArgs e) => CopyText(lastReport, "Report copied.");
    private void CopyProposalClicked(object sender, RoutedEventArgs e) =>
        CopyText(commandProposal, "Proposed user Path copied. It is not applied; review it before using it.");
}
