using System.Diagnostics;
using FocusBlocker.Core;
using Microsoft.UI.Xaml;

namespace FocusBlocker.App;
public sealed partial class MainWindow : Window
{
    private readonly FocusSession session=new();
    private readonly Stopwatch monotonic=Stopwatch.StartNew();
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    public MainWindow()
    {
        InitializeComponent();timer.Tick+=(_,_)=>Tick();Closed+=(_,_)=>timer.Stop();
    }
    private void StartClicked(object sender,RoutedEventArgs e)
    {
        try
        {
            if(!int.TryParse(Minutes.Text,out int minutes))throw new ArgumentException("Enter whole minutes.");
            session.Begin(Intention.Text,minutes,monotonic.Elapsed);SessionIntention.Text=session.Intention;
            Status.Text="Session started.";timer.Start();Tick();
        }
        catch(ArgumentException ex){Status.Text=ex.Message;}
    }
    private void Tick()
    {
        bool was=session.Active;var left=session.Left(monotonic.Elapsed);
        int seconds=(int)Math.Ceiling(left.TotalSeconds);Clock.Text=$"{seconds/60:00}:{seconds%60:00}";
        if(was&&!session.Active){Status.Text="Session complete. Choose your next action.";SessionIntention.Text="No active session";}
        Start.IsEnabled=Intention.IsEnabled=Minutes.IsEnabled=!session.Active;
        Pause.IsEnabled=End.IsEnabled=session.Active;Pause.Content=session.Running?"Pause":"Resume";
        if(!session.Active)timer.Stop();
    }
    private void PauseClicked(object sender,RoutedEventArgs e)
    {if(session.Running){session.Pause(monotonic.Elapsed);Status.Text="Paused.";}else{session.Resume(monotonic.Elapsed);Status.Text="Resumed.";}Tick();}
    private void EndClicked(object sender,RoutedEventArgs e)
    {session.End();SessionIntention.Text="No active session";Status.Text="Ended by you.";Tick();}
}
