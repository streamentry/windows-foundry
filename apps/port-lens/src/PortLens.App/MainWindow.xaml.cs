using System.ComponentModel;
using System.Diagnostics;
using System.Net.Sockets;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PortLens.Core;
using Windows.ApplicationModel.DataTransfer;

namespace PortLens.App;

public sealed partial class MainWindow : Window
{
    private string[] snapshot = [];
    private Endpoint[] endpoints = [];
    private IReadOnlyList<ExcludedRange>? reservations;
    private Dictionary<int, string> names = [];
    private DateTimeOffset? observedAt;
    private string report = "";
    public MainWindow() { InitializeComponent(); Foundry.UsageStatistics.Bind(ShareUsageToggle); }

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

    /// <summary>Runs a System32 tool with fixed arguments: no shell, no elevation, bounded time.</summary>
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
        if (!process.Start()) throw new IOException($"Could not start {exe}.");
        try
        {
            Task<string> stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
            Task<string> stderr = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            string output = await stdout;
            string error = await stderr;
            if (process.ExitCode != 0) throw new IOException($"{exe} failed: {error}");
            return output;
        }
        catch
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { }
            throw;
        }
    }

    private static async Task<IReadOnlyList<ExcludedRange>?> CaptureReservations()
    {
        var all = new List<ExcludedRange>();
        try
        {
            foreach (var (family, name) in new[] { (AddressFamily.InterNetwork, "ipv4"), (AddressFamily.InterNetworkV6, "ipv6") })
                foreach (string protocol in new[] { "TCP", "UDP" })
                    all.AddRange(ExcludedPortRangeParser.Parse(
                        await RunSystemTool("netsh.exe", $"interface {name} show excludedportrange protocol={protocol.ToLowerInvariant()}"), protocol, family));
            return all.AsReadOnly();
        }
        catch (Exception ex) when (ex is IOException or Win32Exception or OperationCanceledException)
        { return null; }
    }

    private async void RefreshClicked(object sender, RoutedEventArgs e)
    {
        Refresh.IsEnabled = Diagnose.IsEnabled = CopyReport.IsEnabled = false;
        observedAt = null; endpoints = []; snapshot = []; reservations = null; report = "";
        Rows.ItemsSource = null; Report.Text = "";
        Status.Text = "Reading endpoints and excluded port ranges...";
        try
        {
            var rows = NetstatParser.Parse(await Task.Run(() => RunSystemTool("netstat.exe", "-ano")));
            reservations = await Task.Run(CaptureReservations);
            names = await Task.Run(() => rows.Select(x => x.ProcessId).Distinct().ToDictionary(x => x, ProcessName));
            endpoints = rows.ToArray();
            snapshot = rows.OrderBy(x => x.Port).ThenBy(x => x.ProcessId)
                .Select(x => $"{x.Protocol}  {x.Local}  →  {x.Remote}  {x.State}  ·  PID {x.ProcessId}  ·  {names[x.ProcessId]}").ToArray();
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
        if (observedAt is not { } at) return;
        try
        {
            if (!int.TryParse(Port.Text, out int port)) throw new ArgumentException("Enter a numeric port.");
            bool connect = Mode.SelectedIndex == 1;
            string protocol = Mode.SelectedIndex == 2 ? "UDP" : "TCP";
            string target = Target.Text.Trim();
            var result = PortDiagnosis.Analyze(endpoints, protocol, target, port, connect, reservations, names);
            report = PortDiagnosis.Report(result, at, $"{protocol} {(connect ? "connect" : "bind")} {target} port {port}");
            Report.Text = report;
            CopyReport.IsEnabled = true;
            Status.Text = $"Verdict: {result.Verdict}.";
        }
        catch (ArgumentException ex) { Report.Text = ex.Message; CopyReport.IsEnabled = false; }
    }

    private void CopyReportClicked(object sender, RoutedEventArgs e)
    {
        if (report.Length == 0) return;
        var package = new DataPackage();
        package.SetText(report);
        Clipboard.SetContent(package);
        Status.Text = "Report copied. It contains local addresses, ports, PIDs and process names only.";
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
        string ranges = reservations is null ? "excluded ranges unavailable" : $"{reservations.Count} excluded range(s)";
        Status.Text = $"{filtered.Length} of {snapshot.Length} endpoints and {ranges} in last snapshot.";
    }
}
