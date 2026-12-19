using ContextMenuManager.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Win32;

namespace ContextMenuManager.App;
public sealed partial class MainWindow : Window
{
    private ShellEntry[] snapshot=[];
    private string[] errors=[];
    private bool hasSnapshot;
    public MainWindow()
    {
        InitializeComponent();
        Foundry.UsageStatistics.Bind(ShareUsageToggle);
        // A timing run that was interrupted can leave its temporary blocks behind; remove only those.
        try { int restored=RemoveOwnBlocks(MenuDiagnosis.TestMarker); if(restored>0)Status.Text=$"Restored {restored} add-on(s) left turned off by an interrupted timing run."; }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { Status.Text=ex.Message; }
    }
    private static (ShellEntry[],string[]) Scan()
    {
        var results=new List<ShellEntry>(); var skipped=new List<string>();
        string[] classes=["*","AllFilesystemObjects","Directory","Directory\\Background","Folder","Drive"];
        foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
        {
            string scope=hive==RegistryHive.CurrentUser?"HKCU":"HKLM";
            try
            {
                using var root=RegistryKey.OpenBaseKey(hive,RegistryView.Registry64);
                foreach(string cls in classes)
                foreach(string type in new[]{"shell","shellex\\ContextMenuHandlers"})
                {
                    string path=@"Software\Classes\"+cls+"\\"+type;
                    try
                    {
                        using var parent=root.OpenSubKey(path,false); if(parent is null)continue;
                        foreach(string name in parent.GetSubKeyNames().Take(501))
                        {
                            if(results.Count>=2000){skipped.Add("Inventory limit reached.");return(results.ToArray(),skipped.ToArray());}
                            try
                            {
                                using var entry=parent.OpenSubKey(name,false); if(entry is null){skipped.Add(scope+" "+path+"\\"+name+": missing");continue;}
                                string label=""; string handler="—";
                                if(type=="shell")
                                {
                                    label=entry.GetValue("MUIVerb",null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string ??
                                        entry.GetValue(null,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string ?? "";
                                }
                                else handler=Inventory.NormalizeHandler(entry.GetValue(null,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string);
                                results.Add(new(scope,cls,type=="shell"?"Legacy verb":"Legacy handler",name,label,scope+"\\"+path+"\\"+name,handler));
                            }
                            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { skipped.Add(scope+" "+path+"\\"+name+": "+ex.Message); }
                        }
                        if(parent.SubKeyCount>500)skipped.Add(scope+" "+path+": per-class scan limited.");
                    }
                    catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { skipped.Add(scope+" "+path+": "+ex.Message); }
                }
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException) { skipped.Add(scope+": "+ex.Message); }
        }
        return(results.ToArray(),skipped.ToArray());
    }
    private async void RefreshClicked(object sender,RoutedEventArgs e)
    {
        Refresh.IsEnabled=Generate.IsEnabled=Compare.IsEnabled=false; hasSnapshot=false; Status.Text="Reading selected registry roots..."; Output.Text=""; snapshot=[]; errors=[];
        try { var result=await Task.Run(Scan); snapshot=result.Item1; errors=result.Item2; hasSnapshot=true; Generate.IsEnabled=Compare.IsEnabled=true; Show(); }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException) { Status.Text=ex.Message; }
        finally { Refresh.IsEnabled=true; }
    }
    private void GenerateClicked(object sender,RoutedEventArgs e)
    {
        if(!hasSnapshot)return;
        try
        {
            ProfileInput.Text=SupportProfile.Encode(SupportProfile.FromInventory(snapshot));
            Status.Text="Profile generated from observed registrations. Review names before sharing."+(errors.Length>0?" Inventory has warnings; profile may be incomplete.":"");
        }
        catch(ArgumentException ex){Status.Text=ex.Message;}
    }
    private void CompareClicked(object sender,RoutedEventArgs e)
    {
        if(!hasSnapshot)return;
        try
        {
            var differences=SupportProfile.Compare(SupportProfile.Decode(ProfileInput.Text),SupportProfile.FromInventory(snapshot));
            Output.Text=differences.Count==0?"No differences within observed supported scope.":string.Join("\n",differences.Select(x=>$"{x.State} | {x.Entry.Scope} | {x.Entry.Class} | {x.Entry.Name} | {x.Entry.Handler}"+(x.PreviousHandler is null?"":" (baseline "+x.PreviousHandler+")")));
            Status.Text=$"{differences.Count} profile differences. Absence is not proof of deletion; nothing changed."+(errors.Length>0?" Current inventory incomplete or warned.":"");
        }
        catch(Exception ex)when(ex is ArgumentException or System.Text.Json.JsonException or InvalidOperationException){Status.Text=ex.Message;}
    }
    private void QueryChanged(object sender,TextChangedEventArgs e)
    { if(Output is not null && Status is not null)Show(); }
    private void Show()
    {
        var matches=Inventory.Filter(snapshot,Query.Text);
        Output.Text=string.Join("\n\n",matches.Select(x=>$"{x.Scope} | {x.Class} | {x.Kind} | {x.Name}\n{x.Label}\n{x.RegistryPath}\nHandler: {x.Handler}").Concat(errors.Select(x=>"Skipped: "+x)));
        Status.Text=$"{matches.Count} of {snapshot.Length} registrations; {errors.Length} warnings. Selected 64-bit legacy roots only. Presence is not proof of a slowdown.";
    }
}
