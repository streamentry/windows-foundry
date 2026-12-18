using Microsoft.UI.Xaml;

namespace DuplicateFinder.App;

public partial class App : Application
{
    private Window? window;
    public App() => InitializeComponent();
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        window = new MainWindow();
        Foundry.AppIcon.Apply(window);
        window.Activate();
    }
}
