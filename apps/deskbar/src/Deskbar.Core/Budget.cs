namespace Deskbar.Core;

/// <summary>When each widget next needs work. Nothing is sampled while the bar cannot be seen.</summary>
public static class Schedule
{
    /// <summary>The clock shows minutes, so it wakes once, at the start of the next minute.</summary>
    public static TimeSpan UntilNextMinute(DateTime now)
    {
        var next = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, now.Kind).AddMinutes(1);
        return next - now;
    }

    /// <summary>CPU and memory sampling interval: none when hidden or minimized, slower in energy saver or on battery.</summary>
    public static TimeSpan? SampleInterval(bool visible, bool minimized, bool energySaver, bool onBattery) =>
        !visible || minimized ? null
        : energySaver ? TimeSpan.FromSeconds(15)
        : onBattery ? TimeSpan.FromSeconds(5)
        : TimeSpan.FromSeconds(3);
}

/// <summary>Counts how often each widget did work, so the bar can show what its own cost is made of.</summary>
public sealed class Budget
{
    private readonly Dictionary<string, int> updates = new(StringComparer.Ordinal);
    public DateTime Since { get; }
    public Budget(DateTime since) => Since = since;
    public void Count(string widget) => updates[widget] = updates.GetValueOrDefault(widget) + 1;
    public int Of(string widget) => updates.GetValueOrDefault(widget);

    /// <summary>"Updates since 09:00: clock 12, battery 2, connection 1, CPU and memory 240 · this bar used 0.8 s of CPU"</summary>
    public string Describe(TimeSpan cpuUsed, IEnumerable<string> widgets) =>
        $"Updates since {Since:HH:mm}: " + string.Join(", ", widgets.Select(w => $"{w} {Of(w)}")) + $" · this bar used {cpuUsed.TotalSeconds:F1} s of CPU";
}
