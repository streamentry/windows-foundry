using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using FocusBlocker.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace FocusBlocker.App;

/// <summary>
/// The intention checkpoint. While a session runs, a switch to a chosen app brings this window forward with the
/// user's own next action. Nothing is blocked: "Stay 5 minutes" always works, and only process names of
/// foreground windows are read, never window contents or keystrokes.
/// </summary>
public sealed partial class MainWindow
{
    private const uint EventSystemForeground = 0x0003, WinEventOutOfContext = 0x0000;
    private static readonly nint TopMost = -1, NoTopMost = -2;
    private const uint NoMove = 0x0002, NoSize = 0x0001, ShowWindowFlag = 0x0040;
    private static MainWindow? watcher;
    private readonly CheckpointPolicy checkpoints = new();
    private nint hook, taskWindow, ownWindow;

    private void OpenAppsOpened(object? sender, object e)
    {
        int own = Environment.ProcessId;
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in Process.GetProcesses())
        {
            using (p) { try { if (p.Id != own && p.MainWindowHandle != 0) names.Add(p.ProcessName); } catch (InvalidOperationException) { } }
        }
        OpenApps.ItemsSource = names.ToList();
    }

    private void AddAppClicked(object sender, RoutedEventArgs e)
    {
        if (OpenApps.SelectedItem is not string name) { Status.Text = "Choose an open app first."; return; }
        var list = CheckpointPolicy.ParseApps(CheckApps.Text).ToList();
        if (!list.Contains(name, StringComparer.OrdinalIgnoreCase)) list.Add(name);
        CheckApps.Text = string.Join(", ", list);
    }

    private unsafe void StartWatchingSwitches()
    {
        if (hook != 0) return;
        ownWindow = WinRT.Interop.WindowNative.GetWindowHandle(this);
        watcher = this;
        hook = SetWinEventHook(EventSystemForeground, EventSystemForeground, 0, &OnForegroundChanged, 0, 0, WinEventOutOfContext);
        if (hook == 0) Status.Text = "Could not watch app switches; the session runs without checkpoints.";
    }

    private void StopWatchingSwitches()
    {
        if (hook != 0) { UnhookWinEvent(hook); hook = 0; }
        if (watcher == this) watcher = null;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static void OnForegroundChanged(nint hook, uint ev, nint hwnd, int idObject, int idChild, uint thread, uint time)
    {
        try { watcher?.ForegroundChanged(hwnd); } catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { }
    }

    private void ForegroundChanged(nint hwnd)
    {
        if (hwnd == 0) return;
        GetWindowThreadProcessId(hwnd, out uint pid);
        bool own = pid == (uint)Environment.ProcessId;
        string name;
        using (var p = Process.GetProcessById((int)pid)) name = p.ProcessName;
        if (!own && !checkpoints.Apps.Contains(name, StringComparer.OrdinalIgnoreCase)) taskWindow = hwnd;
        if (checkpoints.OnForeground(name, own, session.Running, monotonic.Elapsed) == CheckpointDecision.Show) ShowCheckpoint();
    }

    private void ShowCheckpoint()
    {
        CheckpointIntention.Text = session.Intention;
        SessionPanel.Visibility = Visibility.Collapsed;
        CheckpointPanel.Visibility = Visibility.Visible;
        if (IsIconic(ownWindow)) ShowWindow(ownWindow, 4); // SW_SHOWNOACTIVATE
        // Raise above the app without taking the keyboard; the user decides with one click.
        SetWindowPos(ownWindow, TopMost, 0, 0, 0, 0, NoMove | NoSize | ShowWindowFlag);
        BackToTask.Focus(FocusState.Programmatic);
    }

    private void HideCheckpoint()
    {
        CheckpointPanel.Visibility = Visibility.Collapsed;
        SessionPanel.Visibility = Visibility.Visible;
        if (ownWindow != 0) SetWindowPos(ownWindow, NoTopMost, 0, 0, 0, 0, NoMove | NoSize);
    }

    private void BackToTaskClicked(object sender, RoutedEventArgs e)
    {
        checkpoints.Return();
        HideCheckpoint();
        if (taskWindow == 0 || !IsWindow(taskWindow)) Status.Text = "Your task window has closed; this window stays open.";
        else Status.Text = SetForegroundWindow(taskWindow) ? "Back to your task." : "Windows kept this window in front. Switch to your task with Alt+Tab.";
    }

    private void StayClicked(object sender, RoutedEventArgs e)
    {
        checkpoints.Stay(monotonic.Elapsed);
        HideCheckpoint();
        Status.Text = "No check-ins for 5 minutes.";
    }

    [LibraryImport("user32.dll")] private static unsafe partial nint SetWinEventHook(uint min, uint max, nint module, delegate* unmanaged[Stdcall]<nint, uint, nint, int, int, uint, uint, void> callback, uint pid, uint thread, uint flags);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool UnhookWinEvent(nint hook);
    [LibraryImport("user32.dll")] private static partial uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool SetForegroundWindow(nint hwnd);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool SetWindowPos(nint hwnd, nint after, int x, int y, int cx, int cy, uint flags);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool IsWindow(nint hwnd);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool IsIconic(nint hwnd);
    [LibraryImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool ShowWindow(nint hwnd, int cmd);
}
