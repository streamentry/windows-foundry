using System.Runtime.InteropServices;
using Deskbar.Core;
using Microsoft.UI.Xaml;

namespace Deskbar.App;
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
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(2)};
    private CpuSample? previous;
    public MainWindow()
    {
        InitializeComponent();timer.Tick+=(_,_)=>Refresh();Closed+=(_,_)=>timer.Stop();
        Refresh();timer.Start();
    }
    private void Refresh()
    {
        Clock.Text=DateTime.Now.ToString("HH:mm:ss");
        BatteryText.Text="Battery: "+(GetSystemPowerStatus(out var power)?Metrics.Battery(power.Percent,power.AC,power.Flag):"Unavailable");
        if(GetSystemTimes(out var idle,out var kernel,out var user))
        {
            var current=new CpuSample(idle.Value,kernel.Value,user.Value);double? load=previous is null?null:Metrics.CpuLoad(previous,current);previous=current;
            CpuText.Text=load is double percent?$"CPU (sampled group): {percent:F0}%":"CPU: sampling";
            CpuBar.Value=load??0;
        }
        else{previous=null;CpuText.Text="CPU: unavailable";CpuBar.Value=0;}
        var memory=new MemoryStatus { Length=(uint)Marshal.SizeOf<MemoryStatus>() };
        if(GlobalMemoryStatusEx(ref memory)&&memory.Load<=100){MemoryText.Text=$"Physical memory: {memory.Load}%";MemoryBar.Value=memory.Load;}
        else{MemoryText.Text="Memory: unavailable";MemoryBar.Value=0;}
    }
    private void ToggleClicked(object sender,RoutedEventArgs e)
    {
        if(timer.IsEnabled){timer.Stop();previous=null;Toggle.Content="Resume updates";Status.Text="Paused — values are stale";}
        else{previous=null;Refresh();timer.Start();Toggle.Content="Pause updates";Status.Text="Sampling every 2 seconds";}
    }
}
