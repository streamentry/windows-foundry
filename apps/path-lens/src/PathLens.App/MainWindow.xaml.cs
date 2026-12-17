using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.Win32;
using Microsoft.Windows.ApplicationModel.Resources;
using PathLens.Core;
using Windows.ApplicationModel.DataTransfer;

namespace PathLens.App;

public sealed partial class MainWindow : Window
{
    private static readonly ResourceLoader Strings = new();
    private string? proposal;

    public MainWindow()
    {
        InitializeComponent();
        Title = S("WindowTitle");
    }

    private static string S(string key) => Strings.GetString(key);
    private static string F(string key, params object[] args) => string.Format(System.Globalization.CultureInfo.CurrentCulture, S(key), args);

    /// <summary>Reads files on fixed local drives only; never runs or opens them.</summary>
    private sealed class LocalProbe : IFileProbe
    {
        public string? Find(string path)
        {
            try
            {
                string? root = Path.GetPathRoot(path);
                string? dir = Path.GetDirectoryName(path);
                if (root is null || dir is null || new DriveInfo(root).DriveType != DriveType.Fixed || !Directory.Exists(dir)) return null;
                return Directory.EnumerateFiles(dir, Path.GetFileName(path)).FirstOrDefault();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
        }

        public bool IsAppAlias(string path)
        {
            try
            {
                return Path.GetDirectoryName(path)?.EndsWith(@"\Microsoft\WindowsApps", StringComparison.OrdinalIgnoreCase) == true &&
                    File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
        }
    }

    private ShellKind SelectedShell => Shell.SelectedIndex == 1 ? ShellKind.PowerShell : ShellKind.Cmd;

    private static (string Value, bool Expand) ReadValue(RegistryKey hive, string keyName, string name)
    {
        using var key = hive.OpenSubKey(keyName, writable: false);
        if (key?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is not string value) return ("", false);
        return (value, key.GetValueKind(name) == RegistryValueKind.ExpandString);
    }

    private const string MachineKey = @"SYSTEM\CurrentControlSet\Control\Session Manager\Environment";

    private static string Saved(RegistryKey hive, string keyName, string name)
    {
        var (value, expand) = ReadValue(hive, keyName, name);
        return expand ? Environment.ExpandEnvironmentVariables(value) : value;
    }

    private void CommandKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter) { e.Handled = true; CheckClicked(sender, e); }
    }

    private void CopyReportCommandClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            string text = SelectedShell == ShellKind.Cmd ? SessionReport.CmdCommand() : SessionReport.PowerShellCommand(Command.Text.Trim());
            SetClipboard(text);
            Status.Text = F("StatusCopiedCommand", S(SelectedShell == ShellKind.Cmd ? "ShellNameCmd" : "ShellNamePowerShell"));
        }
        catch (ArgumentException) { Status.Text = S("StatusNeedName"); }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException) { Status.Text = S("StatusCopyFailed"); }
    }

    private async void CheckClicked(object sender, RoutedEventArgs e)
    {
        string name = Command.Text.Trim();
        try { CommandResolver.ValidateName(name); }
        catch (ArgumentException) { Status.Text = S("StatusNeedName"); return; }

        var notes = new List<string>();
        SessionReport? report = null;
        if (Report.Text.Trim().Length > 0)
        {
            report = SessionReport.TryParse(Report.Text);
            if (report is null) { Status.Text = S("StatusBadReport"); return; }
            if (report.Shell != SelectedShell)
            {
                Shell.SelectedIndex = report.Shell == ShellKind.PowerShell ? 1 : 0;
                notes.Add(F("StatusShellFromReport", S(report.Shell == ShellKind.Cmd ? "ShellNameCmd" : "ShellNamePowerShell")));
            }
        }
        var shell = SelectedShell;
        Check.IsEnabled = false;
        try
        {
            var probe = new LocalProbe();
            var (session, fresh) = await Task.Run(() =>
            {
                var s = report is null ? null : CommandResolver.Resolve(report.ToInput(name), probe);
                var path = CommandResolver.NewProcessPath(Saved(Registry.LocalMachine, MachineKey, "Path"), Saved(Registry.CurrentUser, "Environment", "Path"), x => x);
                string pathExt = Saved(Registry.LocalMachine, MachineKey, "PATHEXT");
                if (pathExt.Length == 0) pathExt = Environment.GetEnvironmentVariable("PATHEXT") ?? ".COM;.EXE;.BAT;.CMD";
                var input = new ResolveInput(name, shell, path, pathExt, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), false,
                    shell == ShellKind.PowerShell ? report?.ShellCommands : null);
                return (s, CommandResolver.Resolve(input, probe));
            });

            if (session is null)
            {
                SessionBasis.Text = S("BasisNoReport");
                SessionWinner.Text = SessionReasons.Text = SessionRoute.Text = "";
            }
            else
            {
                bool confirmed = false;
                if (report!.Shell == ShellKind.PowerShell && session.Known && session.First is { Kind: not HitKind.ShellCommand } first && report.ObservedFiles.Count > 0)
                {
                    confirmed = string.Equals(first.Target, report.ObservedFiles[0], StringComparison.OrdinalIgnoreCase);
                    if (!confirmed) notes.Add(F("PsMismatch", report.ObservedFiles[0]));
                }
                SessionBasis.Text = S(confirmed ? "BasisPowerShellConfirmed" : "BasisReport");
                Show(session, SessionWinner, SessionReasons, SessionRoute);
            }
            FreshBasis.Text = S(shell == ShellKind.PowerShell && report is not null ? "BasisNewPowerShell" : "BasisNew");
            Show(fresh, FreshWinner, FreshReasons, FreshRoute);

            Stale.IsOpen = session is not null && CommandResolver.IsStale(session, fresh);
            if (Stale.IsOpen) Stale.Message = F("StaleMessage", Describe(session!.First), Describe(fresh.First));
            notes.Insert(0, S("StatusDone"));
            Status.Text = string.Join(" ", notes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException)
        { Status.Text = ex.Message; }
        finally { Check.IsEnabled = true; }
    }

    private static string Describe(Hit? hit) => hit?.Target ?? S("WinnerNone");

    private static void Show(Resolution r, Microsoft.UI.Xaml.Controls.TextBlock winner, Microsoft.UI.Xaml.Controls.TextBlock reasons, Microsoft.UI.Xaml.Controls.TextBox route)
    {
        var lines = new List<string>();
        if (!r.Known)
        {
            winner.Text = S("WinnerUnknown");
            lines.AddRange(r.Unknowns.Select(u => S("Unknown_" + u)));
        }
        else
        {
            winner.Text = r.First is not { } hit ? S("WinnerNone") : F(hit.Kind switch
            {
                HitKind.Script => "WinnerScript",
                HitKind.AppAlias => "WinnerAppAlias",
                HitKind.OpenedByAssociation => "WinnerAssociation",
                HitKind.ShellCommand => "WinnerShellCommand",
                _ => "WinnerProgram",
            }, hit.Target);
            if (r.First?.Entry is { } entry) lines.Add(F("Because", Path.GetDirectoryName(r.First.Target) ?? entry.Raw, S("Scope" + entry.Scope)));
        }
        lines.AddRange(r.Findings.Select(f => S("Finding_" + f)));
        reasons.Text = string.Join(Environment.NewLine, lines);

        var sb = new StringBuilder();
        foreach (var stop in r.Route)
        {
            string marker = S("Stop_" + stop.State);
            sb.Append(marker.PadRight(14)).Append(S("Scope" + stop.Entry.Scope).PadRight(22)).Append(stop.Folder ?? stop.Entry.Raw);
            foreach (string file in stop.Files) sb.Append(Environment.NewLine).Append(' ', 36).Append(Path.GetFileName(file));
            sb.Append(Environment.NewLine);
        }
        route.Text = sb.ToString().TrimEnd();
    }

    private void RefreshClicked(object sender, RoutedEventArgs e)
    {
        proposal = null;
        Copy.IsEnabled = false;
        UserPath.Text = MachinePath.Text = "";
        try
        {
            var user = PathAnalyzer.Analyze(ReadValue(Registry.CurrentUser, "Environment", "Path").Value);
            proposal = user.Proposed;
            UserPath.Text = string.Join(Environment.NewLine, user.Lines);
            MachinePath.Text = ReadValue(Registry.LocalMachine, MachineKey, "Path").Value;
            Summary.Text = F("CleanupSummary", user.Entries, user.DuplicateEntries, user.EmptyEntries);
            Status.Text = S("CleanupReadOnly");
            Copy.IsEnabled = proposal.Length > 0;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            Summary.Text = S("CleanupUnreadable");
            Status.Text = ex.Message;
        }
    }

    private void CopyClicked(object sender, RoutedEventArgs e)
    {
        if (proposal is null) return;
        try { SetClipboard(proposal); Status.Text = S("CleanupCopied"); }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException) { Status.Text = S("StatusCopyFailed"); }
    }

    private static void SetClipboard(string text)
    {
        var data = new DataPackage();
        data.SetText(text);
        Clipboard.SetContent(data);
    }
}
