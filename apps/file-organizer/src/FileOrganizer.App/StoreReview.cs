using FileOrganizer.Core;
using Microsoft.UI.Xaml;
using global::Windows.Services.Store;

namespace FileOrganizer.App;

/// <summary>
/// Asks Windows to show the Microsoft Store's own rating dialog after repeat use (see AGENTS.md "Required review
/// feature"). Completion event: a saved invoice handoff CSV, the end of the monthly job. Rules live in
/// <see cref="ReviewBudget"/>; this class only adds the channel check and the idle wait.
/// </summary>
/// <remarks>
/// Channel exception: only Store-signed MSIX installs ask. Direct downloads (Velopack, unpackaged) and test-signed
/// packages have no Store listing to rate, so they record nothing and never call the API. The request is made once the
/// handoff is saved, after the window has been idle for <see cref="IdleDelay"/> with no batch running and no dialog
/// open; starting another command in that time cancels it, and nothing is spent. The attempt is reserved on disk just
/// before the Store call; failures, offline use and dismissals are never retried.
/// </remarks>
internal static class StoreReview
{
    private static readonly TimeSpan IdleDelay = TimeSpan.FromSeconds(4);
    private static readonly string StatePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WindowsFoundry", "file-organizer", "review-budget.txt");
    private static Microsoft.UI.Dispatching.DispatcherQueueTimer? pending;

    /// <summary>True only in a package signed by the Microsoft Store.</summary>
    private static bool IsStoreInstall()
    {
        try { return global::Windows.ApplicationModel.Package.Current.SignatureKind == global::Windows.ApplicationModel.PackageSignatureKind.Store; }
        catch (InvalidOperationException) { return false; } // no package identity
        catch (System.Runtime.InteropServices.COMException) { return false; }
    }

    private static string Version()
    {
        var v = global::Windows.ApplicationModel.Package.Current.Id.Version;
        return $"{v.Major}.{v.Minor}.{v.Build}.{v.Revision}";
    }

    private static DateOnly Today() => DateOnly.FromDateTime(DateTime.Now);

    /// <summary>Call after the user's handoff CSV is saved. <paramref name="idle"/> says whether the window is idle now.</summary>
    public static void HandoffSaved(Window window, Func<bool> idle)
    {
        if (!IsStoreInstall()) return;
        var budget = new ReviewBudget(StatePath);
        string version = Version();
        try { if (!budget.RecordCompletion(Today(), version)) return; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; } // never ask on doubt

        Cancel();
        var timer = window.DispatcherQueue.CreateTimer();
        timer.Interval = IdleDelay;
        timer.IsRepeating = false;
        timer.Tick += async (t, _) =>
        {
            pending = null;
            if (!idle()) return; // busy: nothing was reserved, so a later completion may ask instead
            try
            {
                if (!budget.TryReserve(Today(), version)) return;
                var context = StoreContext.GetDefault();
                WinRT.Interop.InitializeWithWindow.Initialize(context, WinRT.Interop.WindowNative.GetWindowHandle(window));
                await context.RequestRateAndReviewAppAsync();
            }
            catch (Exception) { } // offline, Store unavailable or file locked: never retry; a reserved attempt stays spent
        };
        pending = timer;
        timer.Start();
    }

    /// <summary>The user started something else: drop a waiting request.</summary>
    public static void Cancel()
    {
        pending?.Stop();
        pending = null;
    }
}
