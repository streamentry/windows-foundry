namespace FocusBlocker.Core;

/// <summary>What to do after the foreground app changed.</summary>
public enum CheckpointDecision { None, Show }

/// <summary>
/// Decides when to show the intention checkpoint: only while a session is running, only for apps the user chose,
/// once per entry into such an app, never during a "stay" period. It never blocks anything; it only asks.
/// Counts stay in memory for the session and are never sent anywhere.
/// </summary>
public sealed class CheckpointPolicy
{
    public const int MaxApps = 20;
    public static readonly TimeSpan StayPeriod = TimeSpan.FromMinutes(5);
    private readonly HashSet<string> apps = new(StringComparer.OrdinalIgnoreCase);
    private string? current;
    private TimeSpan stayUntil = TimeSpan.MinValue;

    public int Shown { get; private set; }
    public int Returned { get; private set; }
    public int Stayed { get; private set; }
    public IReadOnlyCollection<string> Apps => apps;

    /// <summary>Reads process names separated by commas, semicolons or line breaks; ".exe" is optional.</summary>
    public static IReadOnlyList<string> ParseApps(string text)
    {
        var names = new List<string>();
        foreach (string raw in text.Split([',', ';', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string name = raw.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? raw[..^4] : raw;
            if (name.Length is 0 or > 64 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArgumentException($"\"{raw}\" is not an app name. Use names like msedge or discord.");
            if (!names.Contains(name, StringComparer.OrdinalIgnoreCase)) names.Add(name);
        }
        if (names.Count > MaxApps) throw new ArgumentException($"Choose at most {MaxApps} apps.");
        return names;
    }

    /// <summary>Starts a new session: the chosen apps replace the old ones and the counts start at zero.</summary>
    public void Start(IEnumerable<string> chosen)
    {
        apps.Clear(); foreach (string a in chosen) apps.Add(a);
        current = null; stayUntil = TimeSpan.MinValue; Shown = Returned = Stayed = 0;
    }

    /// <summary>Call on every foreground change. Switches to this app itself are ignored.</summary>
    public CheckpointDecision OnForeground(string processName, bool isOwnApp, bool sessionRunning, TimeSpan now)
    {
        if (isOwnApp) return CheckpointDecision.None;
        if (!apps.Contains(processName)) { current = null; return CheckpointDecision.None; }
        if (!sessionRunning || now < stayUntil || string.Equals(current, processName, StringComparison.OrdinalIgnoreCase))
        { current = processName; return CheckpointDecision.None; }
        current = processName; Shown++;
        return CheckpointDecision.Show;
    }

    /// <summary>The user chose to go back to their task.</summary>
    public void Return() { Returned++; current = null; }

    /// <summary>The user chose to stay: no checkpoint for <see cref="StayPeriod"/>.</summary>
    public void Stay(TimeSpan now) { Stayed++; stayUntil = now + StayPeriod; }

    public string Summary() => Shown == 0 ? "No checkpoints this session."
        : $"Checkpoints this session: {Shown}. Went back: {Returned}. Stayed: {Stayed}.";
}
