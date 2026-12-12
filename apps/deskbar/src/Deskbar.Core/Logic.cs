namespace Deskbar.Core;
public sealed record CpuSample(ulong Idle,ulong Kernel,ulong User);
public static class Metrics
{
    public static double? CpuLoad(CpuSample a,CpuSample b)
    {
        if(b.Idle<a.Idle||b.Kernel<a.Kernel||b.User<a.User)return null;
        double idle=b.Idle-a.Idle,total=(double)(b.Kernel-a.Kernel)+(b.User-a.User);
        if(total<=0||idle>total)return null;
        return Math.Clamp(100*(total-idle)/total,0,100);
    }
    public static string Battery(byte percent,byte ac,byte flags)
    {
        if((flags&128)!=0 && flags!=255)return "No system battery";
        string charge=percent<=100?$"{percent}%":"Charge unknown";
        return charge+(ac==1?" · AC":ac==0?" · On battery":" · Power source unknown");
    }
}
