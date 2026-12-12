using System.Text;

namespace ScreenClip.Core;

public sealed record Report(string Title, string Steps, string Expected, string Actual, string Environment);

public static class BugReport
{
    private static string Clean(string value, string label, bool required)
    {
        string text = value.Trim();
        if (required && text.Length == 0) throw new ArgumentException(label + " is required.");
        if (text.Length > 16000) throw new ArgumentException(label + " is too long.");
        if (text.Any(c => char.IsControl(c) && c is not '\r' and not '\n' and not '\t')) throw new ArgumentException(label + " contains unsupported control characters.");
        return text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
    }

    public static string Markdown(Report report)
    {
        var title = Clean(report.Title, "Title", true);
        if (title.Contains('\n') || title.Length > 200) throw new ArgumentException("Use a single title of at most 200 characters.");
        var sections = new (string Name, string Value)[]
        {
            ("Reproduction steps", Clean(report.Steps, "Steps", true)),
            ("Expected behavior", Clean(report.Expected, "Expected behavior", true)),
            ("Actual behavior", Clean(report.Actual, "Actual behavior", true)),
            ("Environment (user supplied)", Clean(report.Environment, "Environment", false))
        };
        var output = new StringBuilder("# Bug report\n\n");
        // Indented blocks keep user-provided Markdown/HTML literal when rendered.
        void Block(string value)
        {
            foreach (var line in value.Split('\n')) output.Append("    ").AppendLine(line);
            output.AppendLine();
        }
        Block(title);
        foreach (var section in sections)
        {
            output.Append("## ").AppendLine(section.Name).AppendLine();
            Block(section.Value.Length == 0 ? "Not supplied" : section.Value);
        }
        return output.ToString();
    }
}
