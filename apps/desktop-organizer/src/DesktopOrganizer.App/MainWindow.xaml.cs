using DesktopOrganizer.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace DesktopOrganizer.App;
public sealed partial class MainWindow : Window
{
    private ShortcutPlan? plan;
    private Dictionary<string, RepairPlan> repairs = new(StringComparer.OrdinalIgnoreCase);

    public MainWindow()
    {
        InitializeComponent();
        Foundry.UsageStatistics.Bind(ShareUsageToggle);
        NewHome.Text = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    }

    private void Busy(bool busy)
    { Preview.IsEnabled=Source.IsEnabled=Destination.IsEnabled=OldHome.IsEnabled=NewHome.IsEnabled=!busy; Copy.IsEnabled=!busy && plan is not null && plan.Items.Any(x=>!x.Conflict); }

    private static MigrationContext Context(string oldHome, string newHome) => new(oldHome, newHome,
        DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).Select(d => d.RootDirectory.FullName).ToArray(),
        File.Exists, Directory.Exists, d => { try { return Directory.EnumerateDirectories(d).ToArray(); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; } });

    private static string Line(ShortcutItem item, RepairPlan? r) =>
        item.Conflict ? $"{item.Name} | Existing destination; skip"
        : r is null ? $"{item.Name} | Copy unchanged"
        : r.State switch
        {
            RepairState.Repaired => $"{item.Name} | Will repair ({r.Rule}): {r.OldTarget} → {r.NewTarget}",
            RepairState.Ambiguous => $"{item.Name} | Ambiguous, copied unchanged: {string.Join(" or ", r.Candidates)}",
            RepairState.Missing => $"{item.Name} | Target missing, copied unchanged: {r.OldTarget}",
            RepairState.Ok => $"{item.Name} | Target exists; copy unchanged",
            _ => $"{item.Name} | {r.Rule}",
        };

    private async void PreviewClicked(object sender,RoutedEventArgs e)
    {
        plan=null; repairs=new(StringComparer.OrdinalIgnoreCase); Results.ItemsSource=null; Busy(true);
        try
        {
            string a=Source.Text.Trim(),b=Destination.Text.Trim(),oldHome=OldHome.Text.Trim(),newHome=NewHome.Text.Trim();
            var (p, found, guessed) = await Task.Run(() =>
            {
                var p = ShortcutBackup.Preview(a, b);
                var links = p.Items.Where(i => i.Name.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                    .Select(i => { var (t, wd) = ShellLinkFile.Read(Path.Combine(p.Source, i.Name)); return new LinkTarget(i.Name, t, wd); }).ToArray();
                string home = oldHome.Length > 0 ? oldHome : Retarget.GuessOldHome(links.Select(l => l.Target)) ?? "";
                var ctx = Context(home, newHome);
                return (p, links.Select(l => Retarget.Plan(l, ctx)).ToDictionary(r => r.Name, StringComparer.OrdinalIgnoreCase), home);
            });
            plan=p; repairs=found;
            if (OldHome.Text.Trim().Length == 0) OldHome.Text = guessed;
            Results.ItemsSource=p.Items.Select(x=>Line(x, found.GetValueOrDefault(x.Name))).ToArray();
            int fix=found.Values.Count(r=>r.State==RepairState.Repaired), amb=found.Values.Count(r=>r.State==RepairState.Ambiguous), miss=found.Values.Count(r=>r.State==RepairState.Missing);
            Status.Text=$"{p.Items.Count} shortcuts reviewed: {fix} can be repaired, {amb} ambiguous, {miss} missing targets. Nothing changed.";
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Runtime.InteropServices.COMException) { Status.Text=ex.Message; }
        finally { Busy(false); }
    }

    private async void CopyClicked(object sender,RoutedEventArgs e)
    {
        var p=plan; var r=repairs; if(p is null)return; Busy(true);
        try
        {
            if(!string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(Source.Text.Trim())),p.Source,StringComparison.OrdinalIgnoreCase) ||
               !string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(Destination.Text.Trim())),p.Destination,StringComparison.OrdinalIgnoreCase))
            { plan=null; Status.Text="Folder changed. Preview again."; return; }
            int fix=r.Values.Count(x=>x.State==RepairState.Repaired);
            var dialog=new ContentDialog { XamlRoot=Root.XamlRoot,Title="Copy shortcuts?",Content=$"Copy eligible shortcut files into {p.Destination}; {fix} copies will point to the repaired target. Existing files and the originals are not changed. Only restore your trusted backups.",PrimaryButtonText="Copy",CloseButtonText="Cancel",DefaultButton=ContentDialogButton.Close };
            if(await dialog.ShowAsync()!=ContentDialogResult.Primary)return;
            plan=null;
            var result=await Task.Run(()=>
            {
                var plain=new ShortcutPlan(p.Source,p.Destination,p.Items.Where(i=>!(r.GetValueOrDefault(i.Name)?.State==RepairState.Repaired)).ToArray());
                var lines=ShortcutBackup.Apply(plain).Select(x=>(x.Name,x.Copied,x.State)).ToList();
                foreach (var item in p.Items.Where(i=>r.GetValueOrDefault(i.Name)?.State==RepairState.Repaired))
                {
                    var fixPlan=r[item.Name];
                    try
                    {
                        if (item.Conflict) throw new IOException("Existing destination in preview; skipped.");
                        string src=Path.Combine(p.Source,item.Name);
                        if (ShortcutBackup.CurrentHash(src)!=item.Hash) throw new IOException("Source changed after preview.");
                        ShellLinkFile.WriteRepaired(src,Path.Combine(p.Destination,item.Name),fixPlan.OldTarget,fixPlan.NewTarget!,fixPlan.NewWorkingDirectory);
                        lines.Add((item.Name,true,$"Repaired and read back: {fixPlan.NewTarget}"));
                    }
                    catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or System.Runtime.InteropServices.COMException)
                    { lines.Add((item.Name,false,ex.Message)); }
                }
                return lines;
            });
            Results.ItemsSource=result.OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).Select(x=>$"{x.Name} | {x.State}").ToArray();
            Status.Text=$"{result.Count(x=>x.Copied)} copied ({result.Count(x=>x.State.StartsWith("Repaired",StringComparison.Ordinal))} repaired); {result.Count(x=>!x.Copied)} skipped/failed. Originals unchanged.";
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { Status.Text=ex.Message; }
        finally { Busy(false); }
    }
}
