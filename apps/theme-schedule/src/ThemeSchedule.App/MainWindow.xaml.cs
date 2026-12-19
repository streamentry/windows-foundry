using Microsoft.UI.Xaml;
using Microsoft.Win32;
using ThemeSchedule.Core;
using Windows.System;
using Windows.UI.ViewManagement;

namespace ThemeSchedule.App;
public sealed partial class MainWindow : Window
{
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(3)};
    private ThemeState? baseline,last;
    private readonly List<string> changes=[];
    public MainWindow(){InitializeComponent();Foundry.UsageStatistics.Bind(ShareUsageToggle);timer.Tick+=(_,_)=>Observe();Closed+=(_,_)=>timer.Stop();}
    private static ThemeState Read()
    {
        bool? apps=null,system=null,contrast=null;
        try
        {
            using var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",false);
            static bool? Value(object? x)=>x is int i&&i is 0 or 1?i==1:null;
            apps=Value(key?.GetValue("AppsUseLightTheme"));system=Value(key?.GetValue("SystemUsesLightTheme"));
        }
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException){}
        try{contrast=new AccessibilitySettings().HighContrast;}
        catch(Exception ex)when(ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException){}
        return new(apps,system,contrast);
    }
    private static string Describe(ThemeState s)=>$"Apps: {ThemeGuard.Describe(s.AppsLight,"Light","Dark")} | System: {ThemeGuard.Describe(s.SystemLight,"Light","Dark")} | High contrast: {ThemeGuard.Describe(s.HighContrast,"On","Off")}";
    private void StartClicked(object sender,RoutedEventArgs e)
    {
        baseline=last=Read();changes.Clear();Start.IsEnabled=false;End.IsEnabled=true;
        Observe();timer.Start();Status.Text="Guard active. It observes only; it cannot prevent changes.";
    }
    private void Observe()
    {
        if(baseline is null)return;
        var current=Read();
        if(last!=current)
        {
            if(changes.Count>=100)changes.RemoveAt(0);
            changes.Add($"{DateTimeOffset.Now:T} | {Describe(current)}");last=current;
        }
        var states=ThemeGuard.Compare(baseline,current);
        Output.Text="Baseline: "+Describe(baseline)+"\nCurrent: "+Describe(current)+"\n\n"+
            string.Join("\n",states.Select(x=>$"{x.Setting}: {x.State}"))+"\n\nObserved transitions:\n"+string.Join("\n",changes);
        Status.Text=states.Any(x=>x.State=="Changed")?"Theme state changed; restore manually if needed.":states.Any(x=>x.State=="Unknown")?"Some settings are unknown.":"Observed values match baseline. No changes made.";
    }
    private void EndClicked(object sender,RoutedEventArgs e){timer.Stop();baseline=null;Start.IsEnabled=true;End.IsEnabled=false;Status.Text="Guard ended. No settings were modified.";}
    private async void SettingsClicked(object sender,RoutedEventArgs e)
    {
        try{if(!await Launcher.LaunchUriAsync(new Uri("ms-settings:personalization-colors")))Status.Text="Could not open color settings.";}
        catch(Exception ex)when(ex is System.Runtime.InteropServices.COMException or ArgumentException){Status.Text=ex.Message;}
    }
}
