namespace MacroRecorder.Core;
public sealed record WindowTarget(long Handle,int ProcessId,long ProcessStartedUtcTicks,string ClassName,string Title)
{
    public bool Valid => Handle!=0&&ProcessId>0&&ProcessStartedUtcTicks>0&&!string.IsNullOrWhiteSpace(ClassName);
}
public sealed record WorkflowStep(WindowTarget Target,string Instruction);
public sealed class Checklist
{
    private readonly List<WorkflowStep> steps=[];
    public IReadOnlyList<WorkflowStep> Steps=>steps.AsReadOnly();
    public int Index{get;private set;}
    public bool Verified{get;private set;}
    public WorkflowStep? Current=>Index<steps.Count?steps[Index]:null;
    public void Add(WindowTarget target,string instruction)
    {
        if(!target.Valid||string.IsNullOrWhiteSpace(instruction)||instruction.Length>500||steps.Count>=100)
            throw new ArgumentException("Capture a valid target, enter an instruction up to 500 characters, and keep at most 100 steps.");
        steps.Add(new(target,instruction.Trim()));Verified=false;
    }
    public bool Verify(WindowTarget? observed)
    {
        Verified=observed is {Valid:true} && Current is { } step && observed==step.Target;
        return Verified;
    }
    public bool Complete()
    {if(!Verified||Current is null)return false;Index++;Verified=false;return true;}
    public void Reset(){Index=0;Verified=false;}
    public void Invalidate()=>Verified=false;
    public void Clear(){steps.Clear();Reset();}
}
