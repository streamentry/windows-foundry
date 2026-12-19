using Microsoft.UI.Xaml;

namespace ThemeSchedule.App;
public partial class App : Application
{
    private Window? window;
    public App() => InitializeComponent();
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Foundry.UsageStatistics.Start("windowsfoundry.themeschedule", "theme-schedule");
        window = new MainWindow();
        window.Closed += (_, _) => Foundry.UsageStatistics.Stop();
        window.Activate();
    }
}
