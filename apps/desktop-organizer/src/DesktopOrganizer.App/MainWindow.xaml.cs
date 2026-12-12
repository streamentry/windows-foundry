using DesktopOrganizer.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace DesktopOrganizer.App;
public sealed partial class MainWindow : Window
{
    private ShortcutPlan? plan;
    public MainWindow()=>InitializeComponent();
    private void Busy(bool busy)
    { Preview.IsEnabled=Source.IsEnabled=Destination.IsEnabled=!busy; Copy.IsEnabled=!busy && plan is not null && plan.Items.Any(x=>!x.Conflict); }
    private async void PreviewClicked(object sender,RoutedEventArgs e)
    {
        plan=null; Results.ItemsSource=null; Busy(true);
        try
        {
            string a=Source.Text.Trim(),b=Destination.Text.Trim();
            var p=await Task.Run(()=>ShortcutBackup.Preview(a,b)); plan=p;
            Results.ItemsSource=p.Items.Select(x=>$"{x.Name} | {(x.Conflict?"Existing destination; skip":"Eligible")}").ToArray();
            Status.Text=$"{p.Items.Count} shortcuts reviewed. Nothing changed.";
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { Status.Text=ex.Message; }
        finally { Busy(false); }
    }
    private async void CopyClicked(object sender,RoutedEventArgs e)
    {
        var p=plan; if(p is null)return; Busy(true);
        try
        {
            if(!string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(Source.Text.Trim())),p.Source,StringComparison.OrdinalIgnoreCase) ||
               !string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(Destination.Text.Trim())),p.Destination,StringComparison.OrdinalIgnoreCase))
            { plan=null; Status.Text="Folder changed. Preview again."; return; }
            var dialog=new ContentDialog { XamlRoot=Root.XamlRoot,Title="Copy shortcuts?",Content=$"Copy eligible shortcut files into {p.Destination}. Existing files will not be overwritten. Only restore your trusted backups.",PrimaryButtonText="Copy",CloseButtonText="Cancel",DefaultButton=ContentDialogButton.Close };
            if(await dialog.ShowAsync()!=ContentDialogResult.Primary)return;
            plan=null;
            var result=await Task.Run(()=>ShortcutBackup.Apply(p));
            Results.ItemsSource=result.Select(x=>$"{x.Name} | {x.State}").ToArray();
            Status.Text=$"{result.Count(x=>x.Copied)} copied; {result.Count(x=>!x.Copied)} skipped/failed. Originals unchanged.";
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { Status.Text=ex.Message; }
        finally { Busy(false); }
    }
}
