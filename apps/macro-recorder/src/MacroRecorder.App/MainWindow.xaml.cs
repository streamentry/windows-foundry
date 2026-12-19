using System.Diagnostics;
using System.Runtime.InteropServices;
using MacroRecorder.Core;
using Microsoft.UI.Xaml;

namespace MacroRecorder.App;
public sealed partial class MainWindow : Window
{
    [LibraryImport("user32.dll")]private static partial nint GetForegroundWindow();
    [LibraryImport("user32.dll")]private static partial uint GetWindowThreadProcessId(nint window,out uint process);
    [LibraryImport("user32.dll",EntryPoint="GetWindowTextW")]private static unsafe partial int GetWindowText(nint window,char* text,int max);
    [LibraryImport("user32.dll",EntryPoint="GetClassNameW")]private static unsafe partial int GetClassName(nint window,char* text,int max);
    private readonly Checklist checklist=new();
    private WindowTarget? target;
    private bool busy;
    private UiSelector? click;
    private bool clickReady;
    public MainWindow() { InitializeComponent(); Foundry.UsageStatistics.Bind(ShareUsageToggle); }
    private static unsafe WindowTarget? Observe()
    {
        nint hwnd=GetForegroundWindow();
        if(hwnd==0||GetWindowThreadProcessId(hwnd,out uint pid)==0||pid==0||pid>int.MaxValue||pid==Environment.ProcessId)return null;
        char* title=stackalloc char[1024];char* cls=stackalloc char[256];
        int tl=GetWindowText(hwnd,title,1024),cl=GetClassName(hwnd,cls,256);
        if(tl<0||tl>=1023||cl<=0||cl>=255)return null;
        try
        {
            using var p=Process.GetProcessById((int)pid);
            long started=p.StartTime.ToUniversalTime().Ticks;
            if(GetForegroundWindow()!=hwnd||GetWindowThreadProcessId(hwnd,out uint check)==0||check!=pid)return null;
            return new((long)hwnd,(int)pid,started,new string(cls,0,cl),new string(title,0,tl));
        }
        catch(Exception ex)when(ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException){return null;}
    }
    private void Refresh()
    {
        Rows.ItemsSource=checklist.Steps.Select((s,i)=>$"{(i<checklist.Index?"Done":i==checklist.Index?"Next":"Queued")} | {s.Instruction} | {s.Target.Title}").ToArray();
        Capture.IsEnabled=Reset.IsEnabled=Clear.IsEnabled=!busy;
        Add.IsEnabled=!busy&&target is not null;
        Verify.IsEnabled=!busy&&checklist.Current is not null;
        Complete.IsEnabled=!busy&&checklist.Verified;
        RecordClick.IsEnabled=!busy;
        CheckClick.IsEnabled=!busy&&click is not null;
        RunClick.IsEnabled=!busy&&click is not null&&clickReady;
    }
    private async Task<WindowTarget?> DelayedObservation()
    {
        busy=true;checklist.Invalidate();Refresh();
        try
        {
            for(int i=3;i>0;i--){Status.Text=$"Switch to the intended window now ({i})...";await Task.Delay(1000);}
            return Observe();
        }
        finally{busy=false;Refresh();}
    }
    private async void CaptureClicked(object sender,RoutedEventArgs e)
    {
        if(busy)return;
        target=await DelayedObservation();
        Target.Text=target is null?"No supported foreground target captured.":$"{target.Title} | {target.ClassName} | PID {target.ProcessId}";
        Status.Text=target is null?"Capture failed. Switch to a supported external window.":"Target captured for this session only.";
        Refresh();
    }
    private void AddClicked(object sender,RoutedEventArgs e)
    {
        if(target is null)return;
        try{checklist.Add(target,Instruction.Text);Instruction.Text="";Status.Text="Manual step added.";Refresh();}
        catch(ArgumentException ex){Status.Text=ex.Message;}
    }
    private async void VerifyClicked(object sender,RoutedEventArgs e)
    {
        if(busy||checklist.Current is null)return;
        var observed=await DelayedObservation();
        Status.Text=checklist.Verify(observed)?"Last observation matched the exact target. You may mark the manual step done.":"Target mismatch or inaccessible. No step completed.";
        Refresh();
    }
    private void CompleteClicked(object sender,RoutedEventArgs e)
    {Status.Text=checklist.Complete()?"Manual step marked done.":"Verification required.";Refresh();}
    private void ResetClicked(object sender,RoutedEventArgs e){checklist.Reset();Status.Text="Restarted. Verify each step again.";Refresh();}
    private void ClearClicked(object sender,RoutedEventArgs e){checklist.Clear();target=null;Target.Text="No target captured";Instruction.Text="";Status.Text="Session cleared.";Refresh();}
    private async void RecordClickClicked(object sender,RoutedEventArgs e)
    {
        if(busy)return;
        busy=true;clickReady=false;Refresh();
        try
        {
            for(int i=3;i>0;i--){Status.Text=$"Point at the control in the other window now ({i})...";await Task.Delay(1000);}
            click=await Task.Run(UiAutomation.RecordUnderPointer);
            ClickStep.Text=click is null?"No click recorded":$"Press \"{click.Name}\" in \"{click.WindowTitle}\" ({click.ProcessName}{(click.AutomationId.Length>0?", id "+click.AutomationId:"")})";
            Status.Text=click is null?"Nothing usable was under the pointer. Point at a named control in another app's window.":"Click recorded for this session. Check it before pressing.";
        }
        catch(Exception ex)when(ex is COMException or InvalidOperationException){click=null;Status.Text="UI Automation could not read that control.";}
        finally{busy=false;Refresh();}
    }
    private async Task ReplayClick(bool press)
    {
        if(busy||click is null)return;
        var step=click;
        busy=true;Refresh();
        try
        {
            var plan=await Task.Run(()=>UiAutomation.Run(step,press));
            clickReady=!press&&plan.Ready;
            Status.Text=plan.Ready?plan.Explanation:plan.Explanation.Contains("Nothing was pressed",StringComparison.Ordinal)?$"Stopped: {plan.Explanation}":$"Stopped: {plan.Explanation} Nothing was pressed.";
        }
        catch(Exception ex)when(ex is COMException or InvalidOperationException){clickReady=false;Status.Text="UI Automation failed. Nothing was pressed.";}
        finally{busy=false;Refresh();}
    }
    private async void CheckClickClicked(object sender,RoutedEventArgs e)=>await ReplayClick(false);
    private async void RunClickClicked(object sender,RoutedEventArgs e)=>await ReplayClick(true);
}
