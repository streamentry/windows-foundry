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

    private static async Task<(Endpoint[] Endpoints, string[] Lines)> Capture()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.SystemDirectory, "netstat.exe"),
                Arguments = "-ano",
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
            if (process.ExitCode != 0) throw new IOException("netstat failed: " + error);
            var rows = NetstatParser.Parse(output);
            var names = rows.Select(x => x.ProcessId).Distinct().ToDictionary(x => x, ProcessName);
            return (rows.ToArray(), rows.OrderBy(x => x.Port).ThenBy(x => x.ProcessId)
                .Select(x => $"{x.Protocol}  {x.Local}  →  {x.Remote}  {x.State}  ·  PID {x.ProcessId}  ·  {names[x.ProcessId]}").ToArray());
        }
        catch
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { }
            throw;
        }
    }

    private async void RefreshClicked(object sender, RoutedEventArgs e)
    {
        Refresh.IsEnabled = Diagnose.IsEnabled = false;
        observedAt = null; endpoints = []; snapshot = []; Rows.ItemsSource = null; Report.Text = "";
        Status.Text = "Reading endpoints...";
        try
        {
            var result = await Task.Run(Capture);
            endpoints = result.Endpoints; snapshot = result.Lines;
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
            var result = PortDiagnosis.Analyze(endpoints, Mode.SelectedIndex == 2 ? "UDP" : "TCP", Target.Text.Trim(), port, Mode.SelectedIndex == 1);
            Report.Text = $"Snapshot: {observedAt:O}\n{result.Summary}\n\n" +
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
