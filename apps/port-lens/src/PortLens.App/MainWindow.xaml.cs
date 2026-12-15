using System.ComponentModel;
using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PortLens.Core;

namespace PortLens.App;

public sealed partial class MainWindow : Window
{
    private string[] snapshot = [];
    private Endpoint[] endpoints = [];
    private DateTimeOffset? observedAt;
    private IReadOnlyList<ExcludedRange>? excluded;
    private Dictionary<int, string> names = [];
    public MainWindow() => InitializeComponent();

    private static string ProcessName(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return process.ProcessName;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception or NotSupportedException)
        { return "Unavailable"; }
    }

    /// <summary>Runs a built-in Windows tool from the system directory with fixed arguments; no shell, no elevation.</summary>
    private static async Task<string> RunSystemTool(string exe, string arguments)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, exe),
                Arguments = arguments,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            }
        };
        if (!process.Start()) throw new IOException("Could not start netstat.");
        try
        {
            Task<string> stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
            Task<string> stderr = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            string output = await stdout;
            string error = await stderr;
            if (process.ExitCode != 0) throw new IOException(exe + " failed: " + error);
            return output;
        }
        catch
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { }
            throw;
        }
    }

    private static async Task<(Endpoint[] Endpoints, string[] Lines, Dictionary<int, string> Names, IReadOnlyList<ExcludedRange>? Excluded)> Capture()
    {
        var rows = NetstatParser.Parse(await RunSystemTool("netstat.exe", "-ano"));
        var names = rows.Select(x => x.ProcessId).Distinct().ToDictionary(x => x, ProcessName);
        // Excluded port ranges explain "access denied" binds that netstat cannot show. If they cannot be read,
        // the diagnosis says so instead of assuming none.
        List<ExcludedRange>? excluded = [];
        try
        {
            foreach (var (family, af) in new[] { ("ipv4", System.Net.Sockets.AddressFamily.InterNetwork), ("ipv6", System.Net.Sockets.AddressFamily.InterNetworkV6) })
                foreach (string protocol in new[] { "tcp", "udp" })
                    excluded.AddRange(ExcludedRangeParser.Parse(await RunSystemTool("netsh.exe", $"interface {family} show excludedportrange protocol={protocol}"), protocol.ToUpperInvariant(), af));
        }
        catch (Exception ex) when (ex is IOException or Win32Exception or OperationCanceledException) { excluded = null; }
        return (rows.ToArray(), rows.OrderBy(x => x.Port).ThenBy(x => x.ProcessId)
            .Select(x => $"{x.Protocol}  {x.Local}  →  {x.Remote}  {x.State}  ·  PID {x.ProcessId}  ·  {names[x.ProcessId]}").ToArray(), names, excluded);
    }

    private async void RefreshClicked(object sender, RoutedEventArgs e)
    {
        Refresh.IsEnabled = Diagnose.IsEnabled = false;
        observedAt = null; endpoints = []; snapshot = []; Rows.ItemsSource = null; Report.Text = "";
        Status.Text = "Reading endpoints...";
        try
        {
            var result = await Task.Run(Capture);
            endpoints = result.Endpoints; snapshot = result.Lines; names = result.Names; excluded = result.Excluded;
            observedAt = DateTimeOffset.Now;
            Diagnose.IsEnabled = true;
            ApplyFilter();
        }
        catch (OperationCanceledException) { Status.Text = "Snapshot timed out. Refresh to retry."; }
        catch (Exception ex) when (ex is IOException or Win32Exception or InvalidOperationException or UnauthorizedAccessException)
        { Status.Text = ex.Message; }
        finally { Refresh.IsEnabled = true; }
    }

    private void DiagnoseClicked(object sender, RoutedEventArgs e)
    {
        if (observedAt is null) return;
        try
        {
            if (!int.TryParse(Port.Text, out int port)) throw new ArgumentException("Enter a numeric port.");
            var result = PortDiagnosis.Analyze(endpoints, Mode.SelectedIndex == 2 ? "UDP" : "TCP", Target.Text.Trim(), port, Mode.SelectedIndex == 1, excluded, names);
            Report.Text = $"{result.Summary}\n\nSnapshot: {observedAt:O}\n" +
                string.Join("\n", result.Evidence.Select(x => $"{x.Protocol} {x.Local} {x.State} PID {x.ProcessId}")) +
                "\n\n" + string.Join("\n", result.Limits);
        }
        catch (ArgumentException ex) { Report.Text = ex.Message; }
    }

    private void FilterChanged(object sender, TextChangedEventArgs e)
    {
        if (Rows is not null && Status is not null) ApplyFilter();
    }

    private void ApplyFilter()
    {
        string query = Filter.Text.Trim();
        var filtered = snapshot.Where(x => x.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
        Rows.ItemsSource = filtered;
        Status.Text = $"{filtered.Length} of {snapshot.Length} endpoints in last snapshot.";
    }
}
