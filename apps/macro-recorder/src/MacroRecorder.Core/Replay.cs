namespace MacroRecorder.Core;

/// <summary>What was recorded for one click: the window (process and exact title) and the control
/// (automation id, control type and visible name).</summary>
public sealed record UiSelector(string ProcessName, string WindowTitle, string AutomationId, int ControlType, string Name)
{
    public bool Valid => ProcessName.Length > 0 && WindowTitle.Length > 0 && Name.Length > 0 && ControlType > 0;
}

public sealed record UiElementInfo(string AutomationId, int ControlType, string Name, bool Enabled);

public sealed record UiWindowInfo(long Handle, string ProcessName, string Title, IReadOnlyList<UiElementInfo> Elements);

public enum ReplayVerdict { Ready, InvalidStep, NoWindow, AmbiguousWindow, NoElement, AmbiguousElement, MeaningChanged, Disabled, DuplicateMeaning }

public sealed record ReplayPlan(ReplayVerdict Verdict, UiWindowInfo? Window, int ElementIndex, string Explanation)
{
    public bool Ready => Verdict == ReplayVerdict.Ready;
}

/// <summary>
/// Decides whether a recorded click may run. It runs only when everything still means what it meant when recorded:
/// exactly one window of the recorded process with the exact title, exactly one matching control, the same control
/// type and visible name, enabled, and no other control in that window with the same type and name. Anything else
/// stops with a reason; it never falls back to coordinates or the nearest match.
/// </summary>
public static class ReplayPlanner
{
    public static ReplayPlan Decide(UiSelector step, IEnumerable<UiWindowInfo> windows)
    {
        if (!step.Valid) return new(ReplayVerdict.InvalidStep, null, -1, "The recorded step is incomplete.");
        var matches = windows.Where(w => string.Equals(w.ProcessName, step.ProcessName, StringComparison.OrdinalIgnoreCase)
                                         && string.Equals(w.Title, step.WindowTitle, StringComparison.Ordinal)).ToArray();
        if (matches.Length == 0) return new(ReplayVerdict.NoWindow, null, -1, $"No window titled \"{step.WindowTitle}\" from {step.ProcessName} is open.");
        if (matches.Length > 1) return new(ReplayVerdict.AmbiguousWindow, null, -1, $"{matches.Length} windows titled \"{step.WindowTitle}\" are open; close the extra ones.");
        var window = matches[0];
        var els = window.Elements;
        int[] candidates = step.AutomationId.Length > 0
            ? Enumerable.Range(0, els.Count).Where(i => els[i].AutomationId == step.AutomationId).ToArray()
            : Enumerable.Range(0, els.Count).Where(i => els[i].ControlType == step.ControlType && SameName(els[i].Name, step.Name)).ToArray();
        if (candidates.Length == 0) return new(ReplayVerdict.NoElement, window, -1, $"\"{step.Name}\" is no longer in the window.");
        if (candidates.Length > 1) return new(ReplayVerdict.AmbiguousElement, window, -1, $"More than one control matches \"{step.Name}\".");
        var i = candidates[0]; var el = els[i];
        if (el.ControlType != step.ControlType || !SameName(el.Name, step.Name))
            return new(ReplayVerdict.MeaningChanged, window, -1, $"The control now reads \"{el.Name}\", not \"{step.Name}\".");
        if (!el.Enabled) return new(ReplayVerdict.Disabled, window, -1, $"\"{step.Name}\" is disabled.");
        if (els.Where((e, j) => j != i && e.ControlType == step.ControlType && SameName(e.Name, step.Name)).Any())
            return new(ReplayVerdict.DuplicateMeaning, window, -1, $"Another control is also labelled \"{step.Name}\".");
        return new(ReplayVerdict.Ready, window, i, $"Ready to press \"{step.Name}\" in \"{window.Title}\".");
    }

    private static bool SameName(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.Ordinal);
}
