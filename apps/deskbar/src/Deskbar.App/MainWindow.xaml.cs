using System.Diagnostics;
using System.Runtime.InteropServices;
using Deskbar.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Networking.Connectivity;
using Windows.System.Power;

namespace Deskbar.App;

/// <summary>
/// Event-driven status: the clock wakes once a minute, battery and connection update on Windows events, and CPU/memory
/// are sampled only while the window is visible and not minimized, more slowly on battery or in energy saver.
/// </summary>
public sealed partial class MainWindow : Window
{
    [StructLayout(LayoutKind.Sequential)]private struct FileTime{public uint Low;public uint High;public readonly ulong Value=>((ulong)High<<32)|Low;}
    [StructLayout(LayoutKind.Sequential)]private struct PowerStatus{public byte AC,Flag,Percent,Reserved;public uint Life,FullLife;}
    [StructLayout(LayoutKind.Sequential)]private struct MemoryStatus
    {public uint Length,Load;public ulong TotalPhysical,AvailablePhysical,TotalPage,AvailablePage,TotalVirtual,AvailableVirtual,AvailableExtendedVirtual;}
    [DllImport("kernel32.dll",ExactSpelling=true)][return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out FileTime idle,out FileTime kernel,out FileTime user);
    [DllImport("kernel32.dll",ExactSpelling=true)][return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out PowerStatus status);
    [DllImport("kernel32.dll",ExactSpelling=true)][return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

    private static readonly string[] Widgets = ["clock", "battery", "connection", "CPU and memory"];
    private readonly DispatcherQueueTimer clockTimer, sampleTimer;
    private readonly Budget budget = new(DateTime.Now);
    private CpuSample? previous;
    private double cpuValue, memoryValue;
    private bool paused, visible = true, minimized, onBattery;

    public MainWindow()
    {
        InitializeComponent();
        Foundry.UsageStatistics.Bind(ShareUsageToggle);
        var queue = DispatcherQueue.GetForCurrentThread();
        clockTimer = queue.CreateTimer(); clockTimer.IsRepeating = false; clockTimer.Tick += (_, _) => { ShowClock(); ScheduleClock(); };
        sampleTimer = queue.CreateTimer(); sampleTimer.IsRepeating = true; sampleTimer.Tick += (_, _) => Sample();
        PowerManager.BatteryStatusChanged += PowerChanged;
        PowerManager.PowerSupplyStatusChanged += PowerChanged;
        PowerManager.RemainingChargePercentChanged += PowerChanged;
        PowerManager.EnergySaverStatusChanged += PowerChanged;
        NetworkInformation.NetworkStatusChanged += NetworkChanged;
        VisibilityChanged += (_, e) => { visible = e.Visible; Reschedule(); };
        AppWindow.Changed += (_, e) => { if (e.DidPresenterChange || e.DidSizeChange) { minimized = AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized }; Reschedule(); } };
        Closed += (_, _) =>
        {
            clockTimer.Stop(); sampleTimer.Stop();
            PowerManager.BatteryStatusChanged -= PowerChanged; PowerManager.PowerSupplyStatusChanged -= PowerChanged;
            PowerManager.RemainingChargePercentChanged -= PowerChanged; PowerManager.EnergySaverStatusChanged -= PowerChanged;
            NetworkInformation.NetworkStatusChanged -= NetworkChanged;
        };
        ShowClock(); ShowBattery(); ShowConnection(); // Reschedule takes the first CPU and memory sample
        ScheduleClock(); Reschedule();
    }

    private void PowerChanged(object? sender, object e) => DispatcherQueue.TryEnqueue(() => { ShowBattery(); Reschedule(); });
    private void NetworkChanged(object? sender) => DispatcherQueue.TryEnqueue(ShowConnection);

    private void ScheduleClock() { clockTimer.Interval = Schedule.UntilNextMinute(DateTime.Now); clockTimer.Start(); }

    private void ShowClock() { Clock.Text = DateTime.Now.ToString("t"); budget.Count("clock"); ShowBudget(); }

    private void ShowBattery()
    {
        bool ok = GetSystemPowerStatus(out var power);
        onBattery = ok && power.AC == 0;
        BatteryText.Text = "Battery: " + (ok ? Metrics.Battery(power.Percent, power.AC, power.Flag) : "Unavailable")
            + (PowerManager.EnergySaverStatus == EnergySaverStatus.On ? " · Energy saver on" : "");
        budget.Count("battery");
    }

    private void ShowConnection()
    {
        var profile = NetworkInformation.GetInternetConnectionProfile();
        var level = profile?.GetNetworkConnectivityLevel() ?? NetworkConnectivityLevel.None;
        string kind = profile is null ? "" : profile.IsWlanConnectionProfile ? " (Wi-Fi)" : profile.IsWwanConnectionProfile ? " (mobile)" : " (wired)";
        ConnectionText.Text = level switch
        {
            NetworkConnectivityLevel.InternetAccess => "Connection: online" + kind,
            NetworkConnectivityLevel.ConstrainedInternetAccess => "Connection: sign-in or limited access" + kind,
            NetworkConnectivityLevel.LocalAccess => "Connection: local network only" + kind,
            _ => "Connection: offline",
        };
        budget.Count("connection");
    }

    private void Sample()
    {
        if (GetSystemTimes(out var idle, out var kernel, out var user))
        {
            var current = new CpuSample(idle.Value, kernel.Value, user.Value); double? load = previous is null ? null : Metrics.CpuLoad(previous, current); previous = current;
            CpuText.Text = load is double percent ? $"CPU (sampled group): {percent:F0}%" : "CPU: sampling";
            cpuValue = load ?? 0; SetBar(CpuTrack, CpuFill, cpuValue);
        }
        else { previous = null; CpuText.Text = "CPU: unavailable"; cpuValue = 0; SetBar(CpuTrack, CpuFill, 0); }
        var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (GlobalMemoryStatusEx(ref memory) && memory.Load <= 100) { MemoryText.Text = $"Physical memory: {memory.Load}%"; memoryValue = memory.Load; SetBar(MemoryTrack, MemoryFill, memoryValue); }
        else { MemoryText.Text = "Memory: unavailable"; memoryValue = 0; SetBar(MemoryTrack, MemoryFill, 0); }
        budget.Count("CPU and memory");
        ShowBudget();
    }

    private readonly Process self = Process.GetCurrentProcess();
    private static void SetBar(FrameworkElement track, FrameworkElement fill, double percent) =>
        fill.Width = Math.Max(0, track.ActualWidth) * Math.Clamp(percent, 0, 100) / 100;

    private void TrackResized(object sender, SizeChangedEventArgs e)
    { SetBar(CpuTrack, CpuFill, cpuValue); SetBar(MemoryTrack, MemoryFill, memoryValue); }

    private void ShowBudget() { self.Refresh(); BudgetText.Text = budget.Describe(self.TotalProcessorTime, Widgets); }

    private void Reschedule()
    {
        var interval = paused ? null : Schedule.SampleInterval(visible, minimized, PowerManager.EnergySaverStatus == EnergySaverStatus.On, onBattery);
        if (interval is null)
        {
            sampleTimer.Stop(); previous = null;
            Status.Text = paused ? "Paused; CPU and memory values are stale." : "Hidden; CPU and memory sampling is asleep.";
            return;
        }
        bool wasAsleep = !sampleTimer.IsRunning;
        if (sampleTimer.Interval != interval.Value || wasAsleep) { sampleTimer.Interval = interval.Value; sampleTimer.Start(); }
        if (wasAsleep) Sample();
        Status.Text = $"CPU and memory every {interval.Value.TotalSeconds:F0} s while visible; clock once a minute; battery and connection when Windows reports a change.";
    }

    private void ToggleClicked(object sender, RoutedEventArgs e)
    {
        paused = !paused;
        Toggle.Content = paused ? "Resume updates" : "Pause updates";
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(Toggle, paused ? "Resume updates" : "Pause updates");
        previous = null;
        Reschedule();
    }
}
