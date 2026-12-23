using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace ContextMenuManager.App;

/// <summary>
/// Entry point. With <see cref="TimeMenuArgument"/> the exe only times one menu and exits, without a window or usage
/// statistics, so third-party menu add-ons load in that process and never in the app. One exe does both because
/// a second program was left out of the Native AOT package.
/// </summary>
internal static class Program
{
    public const string TimeMenuArgument = "--time-menu";

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == TimeMenuArgument) return MenuTimer.Start(args[1..]);
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(_ =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            new App();
        });
        return 0;
    }
}
