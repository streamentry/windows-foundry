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

    private async void DiagnoseClicked(object sender, RoutedEventArgs e)
    {
        Diagnose.IsEnabled = false;
        CommandReport.Text = "";
        try
        {
            string command = Command.Text.Trim();
            string processPath = Environment.GetEnvironmentVariable("PATH") ?? "";
            string pathExt = Environment.GetEnvironmentVariable("PATHEXT") ?? "";
            var result = await Task.Run(() => CommandCandidates.Scan(command, processPath, pathExt, candidate =>
            {
                // Avoid probing mapped/network drives; this is a local, read-only diagnostic.
                try
                {
                    string? root = Path.GetPathRoot(candidate);
                    return root is not null && new DriveInfo(root).DriveType == DriveType.Fixed && File.Exists(candidate);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
            }));
            CommandReport.Text = string.Join(Environment.NewLine, result.Candidates.Select((x,i) => $"{i+1}. {x}"));
            if (result.Candidates.Count == 0) CommandReport.Text = "No candidate found in supported process PATH directories.";
            CommandReport.Text += Environment.NewLine + Environment.NewLine +
                $"{result.Skipped.Count} unsupported entries. Fixed local drives only. This is not shell resolution: aliases, functions, current directory, app aliases and stale shell environments may change the result.";
            Status.Text = "No command was run. Verify in the affected shell (PowerShell: Get-Command -All; cmd: where.exe).";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        { Status.Text = ex.Message; }
        finally { Diagnose.IsEnabled = true; }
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
