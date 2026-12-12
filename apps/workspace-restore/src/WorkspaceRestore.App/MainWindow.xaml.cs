using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WorkspaceRestore.Core;
using Windows.Storage;
using Windows.System;

namespace WorkspaceRestore.App;
public sealed partial class MainWindow : Window
{
    private ResourceState[] rows = [];
    public MainWindow() => InitializeComponent();
    private Checkpoint ReadCheckpoint() => ProjectCheckpoint.Create(ProjectName.Text, NextAction.Text, Resources.Text.Replace("\r\n","\n",StringComparison.Ordinal).Split('\n'));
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
}
