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
        InitializeComponent();timer.Tick+=(_,_)=>Refresh();timer.Start();
        Closed+=(_,_)=>{timer.Stop();shelf.Clear();};
    }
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
