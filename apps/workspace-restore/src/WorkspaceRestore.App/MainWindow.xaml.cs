using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WorkspaceRestore.Core;
using Windows.Storage;
using Windows.System;

namespace WorkspaceRestore.App;
public sealed partial class MainWindow : Window
{
    private ResourceState[] rows = [];
    public MainWindow() { InitializeComponent(); Foundry.UsageStatistics.Bind(ShareUsageToggle); }
    private Checkpoint ReadCheckpoint() => ProjectCheckpoint.Create(ProjectName.Text, NextAction.Text, ProjectCheckpoint.SplitLines(Resources.Text));
    private void SaveClicked(object sender, RoutedEventArgs e)
    {
        try { ProjectCheckpoint.SaveNew(CheckpointFile.Text.Trim(), ReadCheckpoint()); Status.Text = "New checkpoint saved. Existing files were not overwritten."; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        { Status.Text = ex.Message; }
    }
    private void LoadClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            var c = ProjectCheckpoint.Load(CheckpointFile.Text.Trim());
            ProjectName.Text = c.Title; NextAction.Text = c.NextAction; Resources.Text = string.Join(Environment.NewLine,c.Resources);
            rows = []; Results.ItemsSource = null; Open.IsEnabled = false; Status.Text = "Checkpoint loaded. Check resources before opening anything.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Text.Json.JsonException or InvalidOperationException)
        { Status.Text = ex.Message; }
    }
    private async void InspectClicked(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button || !button.IsEnabled) return;
        button.IsEnabled = false; Open.IsEnabled = false; rows = []; Results.ItemsSource = null;
        try
        {
            var c = ReadCheckpoint();
            rows = await Task.Run(() => c.Resources.Select(ProjectCheckpoint.Inspect).ToArray());
            Results.ItemsSource = rows.Select(x => $"{x.State} | {x.Kind} | {x.Resource}").ToArray();
            Status.Text = $"{rows.Length} resources reviewed. Links are not probed; nothing was opened.";
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException) { Status.Text = ex.Message; }
        finally { button.IsEnabled = true; }
    }
    private void Selected(object sender, SelectionChangedEventArgs e)
    {
        int i = Results.SelectedIndex;
        Open.IsEnabled = i >= 0 && i < rows.Length && rows[i].Kind is "Folder" or "Web link";
    }
    private async void OpenClicked(object sender, RoutedEventArgs e)
    {
        int i = Results.SelectedIndex;
        if (i < 0 || i >= rows.Length) return;
        var state = ProjectCheckpoint.Inspect(rows[i].Resource);
        Open.IsEnabled = false;
        try
        {
            bool opened = state.Kind switch
            {
                "Folder" => await Launcher.LaunchFolderAsync(await StorageFolder.GetFolderFromPathAsync(state.Resource)),
                "Web link" => await Launcher.LaunchUriAsync(new Uri(state.Resource)),
                _ => false
            };
            Status.Text = opened ? "Opened selected resource." : "Resource could not be opened.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Runtime.InteropServices.COMException)
        { Status.Text = ex.Message; }
        finally { Selected(sender, null!); }
    }
    private List<ResumeItem> unconfirmed = [];
    private async void ResumeClicked(object sender, RoutedEventArgs e)
    {
        Checkpoint c;
        try { c = ReadCheckpoint(); } catch (ArgumentException ex) { Status.Text = ex.Message; return; }
        var states = await Task.Run(() => c.Resources.Select(ProjectCheckpoint.Inspect).ToArray());
        var views = await Task.Run(ScreenViews.Snapshot);
        await RunResume(ResumePlanner.Plan(states, views));
    }
    private async void RetryClicked(object sender, RoutedEventArgs e)
    {
        var again = await Task.Run(() => unconfirmed.Select(i => ProjectCheckpoint.Inspect(i.Resource)).ToArray());
        var views = await Task.Run(ScreenViews.Snapshot);
        await RunResume(ResumePlanner.Plan(again, views));
    }
    private async Task RunResume(IReadOnlyList<ResumeItem> plan)
    {
        Resume.IsEnabled = Retry.IsEnabled = Open.IsEnabled = false; rows = [];
        Status.Text = "Opening what is not already on screen...";
        var outcome = new Dictionary<ResumeItem, string>();
        foreach (var item in plan.Where(p => p.Step == ResumeStep.Open))
        {
            bool launched;
            try
            {
                launched = item.Kind == "Folder"
                    ? await Launcher.LaunchFolderAsync(await StorageFolder.GetFolderFromPathAsync(item.Resource))
                    : await Launcher.LaunchFileAsync(await StorageFile.GetFileFromPathAsync(item.Resource));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Runtime.InteropServices.COMException) { launched = false; }
            outcome[item] = launched ? "launched" : "could not be opened";
        }
        var waiting = plan.Where(p => p.Step == ResumeStep.Open && outcome[p] == "launched").ToList();
        for (int i = 0; i < 30 && waiting.Count > 0; i++)
        {
            await Task.Delay(500);
            var views = await Task.Run(ScreenViews.Snapshot);
            waiting.RemoveAll(p => { bool shown = ResumePlanner.IsShown(p.Resource, p.Kind, views); if (shown) outcome[p] = "opened and confirmed on screen"; return shown; });
        }
        foreach (var p in waiting) outcome[p] = "launched but not confirmed on screen";
        string Line(ResumeItem p) => p.Step switch
        {
            ResumeStep.AlreadyOpen => "Already open (not opened again)",
            ResumeStep.Missing => "Missing: not opened. Check whether it was moved or renamed",
            ResumeStep.LinkNotVerified => "Link: not opened by Resume; use Open selected",
            ResumeStep.Unsupported => "Not supported",
            _ => char.ToUpperInvariant(outcome[p][0]) + outcome[p][1..],
        };
        Results.ItemsSource = plan.Select(p => $"{Line(p)} | {p.Kind} | {p.Resource}").ToArray();
        unconfirmed = plan.Where(p => p.Step == ResumeStep.Open && !outcome[p].StartsWith("opened", StringComparison.Ordinal)).ToList();
        int ready = plan.Count(p => p.Step == ResumeStep.Open && outcome[p].StartsWith("opened", StringComparison.Ordinal));
        Status.Text = ResumePlanner.Summary(ready, plan.Count(p => p.Step == ResumeStep.AlreadyOpen), unconfirmed.Count,
            plan.Count(p => p.Step == ResumeStep.Missing), plan.Count(p => p.Step is ResumeStep.Unsupported or ResumeStep.LinkNotVerified));
        Resume.IsEnabled = true; Retry.IsEnabled = unconfirmed.Count > 0;
    }
}
