using LocalDictation.Core;
using Microsoft.UI.Xaml;

namespace LocalDictation.App;
public sealed partial class MainWindow : Window
{
    private CancellationTokenSource? operation;
    public MainWindow(){InitializeComponent();Closed+=(_,_)=>operation?.Cancel();}
    private void CancelClicked(object sender,RoutedEventArgs e)=>operation?.Cancel();
    private async void RunClicked(object sender,RoutedEventArgs e)
    {
        if(operation is not null)return;
        if(Trusted.IsChecked!=true){Status.Text="Confirm that you trust the chosen local engine and model.";return;}
        using var token=new CancellationTokenSource();operation=token;
        Run.IsEnabled=false;Cancel.IsEnabled=true;Output.Text="";Status.Text="Running selected local engine...";
        try
        {
            var options=new TranscriptionOptions(Engine.Text.Trim(),Model.Text.Trim(),Audio.Text.Trim(),Language.SelectedIndex switch{1=>"en",2=>"vi",_=>"auto"},Prompt.Text.Trim());
            var result=await Task.Run(()=>Transcription.Run(options,token.Token),token.Token);
            token.Token.ThrowIfCancellationRequested();
            Output.Text=result.Text;
            Status.Text=(result.Text.Length==0?"No transcript returned.":"Transcription returned; review accuracy before use.")+
                (result.CleanupWarning is null?"":" "+result.CleanupWarning);
        }
        catch(OperationCanceledException){Status.Text="Cancelled or timed out. No result claimed.";}
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
        {Status.Text=ex.Message;}
        finally{operation=null;Run.IsEnabled=true;Cancel.IsEnabled=false;}
    }
}
