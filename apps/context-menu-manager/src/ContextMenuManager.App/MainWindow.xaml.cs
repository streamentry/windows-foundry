using ContextMenuManager.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Win32;

namespace ContextMenuManager.App;
public sealed partial class MainWindow : Window
{
    private ShellEntry[] snapshot=[];
    private string[] errors=[];
    public MainWindow()=>InitializeComponent();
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
        Refresh.IsEnabled=false; Status.Text="Reading selected registry roots..."; Output.Text=""; snapshot=[]; errors=[];
        try { var result=await Task.Run(Scan); snapshot=result.Item1; errors=result.Item2; Show(); }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException) { Status.Text=ex.Message; }
        finally { Refresh.IsEnabled=true; }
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
