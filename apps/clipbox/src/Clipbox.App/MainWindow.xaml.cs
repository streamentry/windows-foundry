using Clipbox.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace Clipbox.App;
public sealed partial class MainWindow : Window
{
    private readonly SnippetShelf shelf=new();
    private Snippet[] rows=[];
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(5)};
    public MainWindow()
    {
        InitializeComponent();Foundry.UsageStatistics.Bind(ShareUsageToggle);timer.Tick+=(_,_)=>Refresh();timer.Start();
        Clipboard.ContentChanged+=ClipboardChanged;
        Closed+=(_,_)=>{timer.Stop();Clipboard.ContentChanged-=ClipboardChanged;shelf.Clear();};
    }
    private readonly CapturePolicy policy=new();
    private int skipped,kept;
    private void CaptureToggled(object sender,RoutedEventArgs e)
    {
        policy.Enabled=CaptureOn.IsOn;
        CaptureStatus.Text=policy.Enabled?(policy.Allowed.Count==0?"Capture is on, but no apps are named, so nothing is kept.":$"Capturing text copied from: {string.Join(", ",policy.Allowed)}."):"Capture is off.";
    }
    private void AllowedChanged(object sender,TextChangedEventArgs e){policy.SetAllowed(AllowedApps.Text);if(CaptureStatus is not null)CaptureToggled(sender,new RoutedEventArgs());}
    private readonly Dictionary<CaptureDecision,int> skippedBy=[];
    private async void ClipboardChanged(object? sender,object e)
    {
        if(!policy.Enabled)return;
        var decision=CaptureDecision.ChangedWhileReading;string? text=null,source=null;
        try
        {
            // Check owner and signals before reading any text, read only if the source qualifies, then confirm
            // the clipboard did not change in between (otherwise the text could belong to another app).
            var seq=ClipboardSource.Sequence;
            var before=ClipboardSource.Describe("x");
            decision=policy.Decide(before);
            if(decision==CaptureDecision.Capture)
            {
                // Another program (for example a second clipboard tool) may hold the clipboard open for a moment;
                // retry briefly while the content is unchanged.
                for(var attempt=0;attempt<4&&text is null&&ClipboardSource.Sequence==seq;attempt++)
                {
                    if(attempt>0)await Task.Delay(40*attempt);
                    try{var view=Clipboard.GetContent();text=view.Contains(StandardDataFormats.Text)?await view.GetTextAsync():null;}
                    catch(Exception ex)when(ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException){text=null;}
                }
                decision=ClipboardSource.Sequence!=seq?CaptureDecision.ChangedWhileReading:policy.Decide(before with{Text=text});
                source=before.SourceExe;
            }
        }
        catch(Exception ex)when(ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException){decision=CaptureDecision.ChangedWhileReading;}
        if(decision==CaptureDecision.Capture&&text is not null&&source is not null)
        {
            shelf.AddCaptured(text,source,Duration.SelectedIndex switch{0=>5,2=>60,_=>30},DateTimeOffset.UtcNow);
            kept++;Refresh();CaptureStatus.Text=$"Kept text from {source}. Kept {kept}. {SkippedSummary()}";
        }
        else
        {
            skipped++;skippedBy[decision]=skippedBy.GetValueOrDefault(decision)+1;
            CaptureStatus.Text=$"Not kept: {Reason(decision)}. Kept {kept}. {SkippedSummary()}";
        }
    }
    private string SkippedSummary()=>skipped==0?"Nothing skipped.":$"Skipped {skipped}: "+string.Join(", ",skippedBy.OrderByDescending(x=>x.Value).Select(x=>$"{x.Value} {Reason(x.Key)}"))+".";
    private static string Reason(CaptureDecision d)=>d switch
    {
        CaptureDecision.ExcludedBySource=>"the source asked not to be recorded",
        CaptureDecision.UnknownSource=>"unknown source app",
        CaptureDecision.NotAllowed=>"app not on your list",
        CaptureDecision.NoText=>"no text",
        CaptureDecision.TooLong=>"longer than 4,096 characters",
        CaptureDecision.ChangedWhileReading=>"the clipboard changed while reading",
        _=>"capture paused",
    };
    private void Refresh()
    {
        Guid? selected=Rows.SelectedIndex>=0 && Rows.SelectedIndex<rows.Length?rows[Rows.SelectedIndex].Id:null;
        rows=shelf.Find(Query.Text,DateTimeOffset.UtcNow).ToArray();
        Rows.ItemsSource=rows.Select(x=>$"{x.Title} | expires {x.ExpiresAt.ToLocalTime():HH:mm}").ToArray();
        Rows.SelectedIndex=selected is Guid id?Array.FindIndex(rows,x=>x.Id==id):-1;
        ShowSelected();
    }
    private void AddClicked(object sender,RoutedEventArgs e)
    {
        try { shelf.Add(SnippetName.Text,Body.Text,Duration.SelectedIndex switch{0=>5,2=>60,_=>30},DateTimeOffset.UtcNow);SnippetName.Text=Body.Text="";Refresh();Status.Text="Snippet added."; }
        catch(ArgumentException ex){Status.Text=ex.Message;}
    }
    private void ClearClicked(object sender,RoutedEventArgs e)
    {shelf.Clear();SnippetName.Text=Body.Text="";Refresh();Status.Text="Session snippets cleared (not secure memory erasure).";}
    private void QueryChanged(object sender,TextChangedEventArgs e)
    {if(Rows is not null&&Preview is not null&&Copy is not null)Refresh();}
    private void Selected(object sender,SelectionChangedEventArgs e){if(Preview is not null&&Copy is not null)ShowSelected();}
    private Snippet? SelectedSnippet()=>Rows.SelectedIndex>=0&&Rows.SelectedIndex<rows.Length?shelf.Get(rows[Rows.SelectedIndex].Id,DateTimeOffset.UtcNow):null;
    private void ShowSelected(){var s=SelectedSnippet();Preview.Text=s?.Body??"";Copy.IsEnabled=s is not null;}
    private void CopyClicked(object sender,RoutedEventArgs e)
    {
        var s=SelectedSnippet();if(s is null){Refresh();return;}
        try
        {
            var data=new DataPackage();data.SetText(s.Body);
            var options=new ClipboardContentOptions { IsAllowedInHistory=false,IsRoamable=false };
            Status.Text=Clipboard.SetContentWithOptions(data,options)?"Copied; other apps may read the clipboard.":"Copy refused; no fallback.";
        }
        catch(Exception ex)when(ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException){Status.Text="Copy failed: "+ex.Message;}
    }
}
