using Foundry.Telemetry;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Foundry;

/// <summary>
/// Anonymous usage statistics for a WinUI Foundry app (docs/agents/telemetry.md). Compiled into every WinUI app by
/// Directory.Build.targets, so each app's entry project references libs/Foundry.Telemetry.
///
/// App.OnLaunched calls <see cref="Start"/> before creating the window and <see cref="Stop"/> when it closes; the
/// window's Settings flyout calls <see cref="Bind"/> on its "Share anonymous usage statistics" switch. A session lasts
/// from launch to close. Only allowlisted lifecycle events are sent; nothing here sees the app's content.
/// </summary>
internal static class UsageStatistics
{
    private static TelemetryClient client = TelemetryClient.Unconfigured();

    public static TelemetryClient Client => client;

    /// <param name="appId">The app's appId from app.foundry.json in lowercase.</param>
    /// <param name="slug">The app's folder name under apps/.</param>
    public static void Start(string appId, string slug)
    {
        client = FoundryTelemetry.Create(appId, slug, typeof(UsageStatistics).Assembly);
        client.Foreground();
    }

    public static void Stop() => client.Background();

    /// <summary>On by default when the build has telemetry configuration; disabled (and off) when it has none.</summary>
    public static void Bind(ToggleSwitch toggle)
    {
        toggle.IsOn = client.Enabled;
        toggle.IsEnabled = client.Available;
        toggle.Toggled += (_, _) => client.SetEnabled(toggle.IsOn);
    }
}
