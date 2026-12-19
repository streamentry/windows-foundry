using System.Globalization;
using BatchConverter.Core;
using BatchConverter.Windows;
using Microsoft.UI.Xaml;

namespace BatchConverter.App;

public sealed partial class MainWindow : Window
{
    private CancellationTokenSource? operation;
    public MainWindow()
    {
        InitializeComponent();
        Foundry.UsageStatistics.Bind(ShareUsageToggle);
        Closed += (_, _) => operation?.Cancel();
    }
    private void CancelClicked(object sender, RoutedEventArgs e) => operation?.Cancel();

    private DeliveryContract ReadContract()
    {
        if (!int.TryParse(Width.Text, NumberStyles.None, CultureInfo.InvariantCulture, out int width) ||
            !int.TryParse(Height.Text, NumberStyles.None, CultureInfo.InvariantCulture, out int height) ||
            !int.TryParse(MinSide.Text, NumberStyles.None, CultureInfo.InvariantCulture, out int min) ||
            !long.TryParse(Kilobytes.Text, NumberStyles.None, CultureInfo.InvariantCulture, out long kb) || kb is < 1 or > 50000)
            throw new ArgumentException("Enter whole numbers for width, height, minimum side and size.");
        var contract = new DeliveryContract(width, height, kb * 1000)
        {
            Name = ContractName.Text.Trim(),
            Canvas = CanvasMode.SelectedIndex == 1 ? Core.CanvasMode.Pad : Core.CanvasMode.Fit,
            MinLongestSide = min,
            Background = Background.Text.Trim().ToUpperInvariant(),
            NamePattern = NamePattern.Text.Trim(),
        };
        contract.Validate();
        return contract;
    }

    private void ShowContract(DeliveryContract c)
    {
        ContractName.Text = c.Name;
        CanvasMode.SelectedIndex = c.Canvas == Core.CanvasMode.Pad ? 1 : 0;
        Width.Text = c.MaxWidth.ToString(CultureInfo.InvariantCulture);
        Height.Text = c.MaxHeight.ToString(CultureInfo.InvariantCulture);
        MinSide.Text = c.MinLongestSide.ToString(CultureInfo.InvariantCulture);
        Kilobytes.Text = (c.MaxBytes / 1000).ToString(CultureInfo.InvariantCulture);
        Background.Text = c.Background;
        NamePattern.Text = c.NamePattern;
    }

    private void LoadClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            var c = ContractFile.Load(ContractPath.Text.Trim());
            if (c.MaxBytes % 1000 != 0) throw new ArgumentException("This contract's byte limit is not a whole number of KB; edit the file to use one.");
            if (Math.Abs(c.QualityFloor - 0.45) > 1e-9) throw new ArgumentException("This app uses quality floor 0.45; edit the contract file to match.");
            ShowContract(c);
            Status.Text = $"Loaded contract '{c.Name}', revision {c.Revision}.";
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        { Status.Text = ex.Message; }
    }

    private void SaveClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            string path = ContractPath.Text.Trim();
            if (!Path.IsPathFullyQualified(path) || !path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Enter a full path ending in .json.");
            var contract = ReadContract();
            int revision = File.Exists(path) ? ContractFile.Load(path).Revision + 1 : 1;
            ContractFile.Save(path, contract with { Revision = revision });
            Status.Text = $"Saved contract '{contract.Name}', revision {revision}.";
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        { Status.Text = ex.Message; }
    }

    private async void RunClicked(object sender, RoutedEventArgs e)
    {
        if (operation is not null) return;
        using var cts = new CancellationTokenSource();
        operation = cts;
        Run.IsEnabled = false; Cancel.IsEnabled = true;
        Output.Text = ""; Status.Text = "Preparing batch...";
        var lines = new List<string>();
        var rows = new List<DeliveryRow>();
        string? output = null;
        DeliveryContract? contract = null;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            contract = ReadContract();
            string source = DeliveryPaths.LocalFolder(Source.Text.Trim());
            string parent = Destination.Text.Trim();
            var files = Directory.EnumerateFiles(source).Where(DeliveryRunner.Supports).Order(StringComparer.OrdinalIgnoreCase).Take(251).ToArray();
            if (files.Length == 0) throw new ArgumentException("No supported images found in the top-level source folder.");
            if (files.Length > 250) throw new ArgumentException("Choose at most 250 images per batch.");
            output = DeliveryPaths.CreateOutput(source, parent);
            lines.Add("Output: " + output);
            for (int i = 0; i < files.Length; i++)
            {
                cts.Token.ThrowIfCancellationRequested();
                Status.Text = $"Converting {i + 1} of {files.Length}…";
                var row = await DeliveryRunner.ConvertAsync(files[i], output, i + 1, contract, cts.Token);
                rows.Add(row);
                lines.Add(row.Result == "PASS"
                    ? $"{row.SourceFile} | PASS → {row.OutputFile}, {row.Width}×{row.Height}, {row.Bytes:N0} bytes, quality {row.Quality:0.00}" +
                      (row.Reasons is { Count: > 0 } n ? " — " + string.Join(" ", n) : "")
                    : $"{row.SourceFile} | {row.Result} — {string.Join(" ", row.Reasons ?? [])}");
                Output.Text = string.Join(Environment.NewLine, lines);
            }
            Status.Text = $"{rows.Count(r => r.Result == "PASS")} passed, {rows.Count(r => r.Result == "FAIL")} failed, {rows.Count(r => r.Result == "INFEASIBLE")} infeasible, " +
                $"{rows.Count(r => r.Result == "SKIPPED")} skipped in {clock.Elapsed.TotalSeconds:F1} s. Manifest: {DeliveryManifest.FileName}. " +
                "Checked against your contract only; a marketplace may have other rules.";
        }
        catch (OperationCanceledException) { Status.Text = "Cancelled. Completed outputs remain and are listed in the manifest."; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Runtime.InteropServices.COMException)
        { Status.Text = ex.Message; }
        finally
        {
            if (output is not null && contract is not null && rows.Count > 0)
            {
                try { DeliveryManifest.Write(output, contract, rows); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Status.Text += " Manifest could not be written: " + ex.Message; }
            }
            Output.Text = string.Join(Environment.NewLine, lines);
            operation = null; Run.IsEnabled = true; Cancel.IsEnabled = false;
        }
    }
}
