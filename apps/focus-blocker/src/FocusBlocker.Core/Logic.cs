namespace FocusBlocker.Core;

public sealed class FocusSession
{
    private TimeSpan remaining;
    private TimeSpan started;
    public string Intention { get; private set; }="";
    public bool Running { get; private set; }
    public bool Active { get; private set; }
    public void Begin(string intention,int minutes,TimeSpan now)
    {
        if(string.IsNullOrWhiteSpace(intention)||intention.Length>500||minutes is <1 or >120)throw new ArgumentException("Enter a next action and 1–120 minutes.");
        Intention=intention.Trim();remaining=TimeSpan.FromMinutes(minutes);started=now;Running=true;Active=true;
    }
    public TimeSpan Left(TimeSpan now)
    {
        if(!Active)return TimeSpan.Zero;
        var value=Running?remaining-(now>=started?now-started:TimeSpan.Zero):remaining;
        if(value<=TimeSpan.Zero){End();return TimeSpan.Zero;}
        return value;
    }
    public void Pause(TimeSpan now)
    {
        if(!Running)return;
        var value=Left(now);if(!Active)return;
        remaining=value;Running=false;
    }
    public void Resume(TimeSpan now){if(Active&&!Running){started=now;Running=true;}}
    public void End(){Active=false;Running=false;remaining=TimeSpan.Zero;}
}
