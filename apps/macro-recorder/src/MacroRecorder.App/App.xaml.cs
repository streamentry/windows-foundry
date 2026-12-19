using Microsoft.UI.Xaml;

namespace MacroRecorder.App;
public partial class App : Application
{
    private Window? window;
    public App() => InitializeComponent();
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        Foundry.UsageStatistics.Start("windowsfoundry.macrorecorder", "macro-recorder");
        window = new MainWindow();
        window.Closed += (_, _) => Foundry.UsageStatistics.Stop();
        Foundry.AppIcon.Apply(window);
        window.Activate();
    }
}
