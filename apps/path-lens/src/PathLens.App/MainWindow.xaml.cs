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
