namespace WorkspaceRestore.Core;

/// <summary>Something visible on screen: a top-level window title, or a tab inside a window. ClassName is the
/// top-level window class (File Explorer uses CabinetWClass).</summary>
public sealed record OpenView(string ClassName, string Name);

public enum ResumeStep { Open, AlreadyOpen, Missing, Unsupported, LinkNotVerified }

public sealed record ResumeItem(string Resource, string Kind, ResumeStep Step);

/// <summary>
/// Decides what Resume does for each checkpoint resource and verifies afterwards that each one is really on screen.
/// Folders count as shown when a File Explorer window or tab is named after the folder (or its full path); files when
/// a window or tab is named after the file ("notes.txt", "notes.txt - Notepad", "*notes.txt - Notepad", Notepad tab "notes.txt. Unmodified.").
/// Anything already shown is not opened again, so Resume never creates duplicates of what it can see.
/// </summary>
public static class ResumePlanner
{
    public static IReadOnlyList<ResumeItem> Plan(IEnumerable<ResourceState> states, IReadOnlyCollection<OpenView> views) =>
        states.Select(s => new ResumeItem(s.Resource, s.Kind, s.Kind switch
        {
            "Folder" or "File" => IsShown(s.Resource, s.Kind, views) ? ResumeStep.AlreadyOpen : ResumeStep.Open,
            "Web link" => ResumeStep.LinkNotVerified,
            "Unknown" => ResumeStep.Missing,
            _ => ResumeStep.Unsupported,
        })).ToArray();

    public static bool IsShown(string resource, string kind, IEnumerable<OpenView> views)
    {
        string full = resource.TrimEnd('\\', '/');
        string name = Path.GetFileName(full);
        if (name.Length == 0) return false;
        foreach (var v in views)
        {
            string t = v.Name.Trim();
            if (kind == "Folder")
            {
                if (v.ClassName != "CabinetWClass") continue;
                if (Same(t, name) || Same(t, full) || t.StartsWith(name + " - ", StringComparison.OrdinalIgnoreCase)
                    || t.StartsWith(full + " - ", StringComparison.OrdinalIgnoreCase)) return true;
            }
            else if (kind == "File")
            {
                if (v.ClassName == "CabinetWClass") continue;
                string u = t.TrimStart('*', '•', ' ');
                if (Same(u, name) || u.StartsWith(name + " - ", StringComparison.OrdinalIgnoreCase) || u.StartsWith(name + ". ", StringComparison.OrdinalIgnoreCase)
                    || Same(u, full) || u.StartsWith(full + " - ", StringComparison.OrdinalIgnoreCase)) return true;
            }
        }
        return false;
    }

    /// <summary>One-line outcome for the status bar.</summary>
    public static string Summary(int ready, int alreadyOpen, int failed, int missing, int other) =>
        $"Ready {ready + alreadyOpen} (opened {ready}, already open {alreadyOpen}). Not confirmed {failed}. Missing {missing}. Not handled {other}.";

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
