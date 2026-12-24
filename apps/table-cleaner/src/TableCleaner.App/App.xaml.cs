using Microsoft.UI.Xaml;

namespace TableCleaner.App;

public partial class App : Application
{
    private Window? window;
    public App()
    {
        // QA only: FOUNDRY_UI_LANGUAGE (for example qps-ploc or de-DE) overrides the Windows display language so a
        // locale can be checked without changing the user's Windows settings. Unset, Windows decides.
        if (Environment.GetEnvironmentVariable("FOUNDRY_UI_LANGUAGE") is { Length: > 0 } language)
            Microsoft.Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = language;
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // Anonymous usage statistics, on by default with a switch in Settings (docs/agents/telemetry.md).
        Foundry.UsageStatistics.Start("windowsfoundry.tablecleaner", "table-cleaner");
        window = new MainWindow();
        window.Closed += (_, _) => Foundry.UsageStatistics.Stop();
        Foundry.AppIcon.Apply(window);
        window.Activate();
    }
}
