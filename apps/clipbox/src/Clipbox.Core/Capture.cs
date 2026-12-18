namespace Clipbox.Core;

/// <summary>What the clipboard offered, as seen at the moment it changed.</summary>
/// <param name="SourceExe">File name of the process that owns the clipboard, or null when Windows does not say.</param>
/// <param name="Formats">Names of the registered formats present (standard formats need not be listed).</param>
/// <param name="HistoryOptOut">True when CanIncludeInClipboardHistory is present with value 0.</param>
/// <param name="Text">Plain text, or null when there is none.</param>
public sealed record ClipboardOffer(string? SourceExe, IReadOnlyCollection<string> Formats, bool HistoryOptOut, string? Text);

/// <summary>ChangedWhileReading: the clipboard changed between the source check and the read, so the text may
/// belong to another app; it is refused.</summary>
public enum CaptureDecision { Capture, Paused, ExcludedBySource, UnknownSource, NotAllowed, NoText, TooLong, ChangedWhileReading }

/// <summary>
/// Opt-in capture that keeps only text copied from apps the user named. Everything else fails closed:
/// an unknown source, a source not on the list, any exclusion signal, no text or text over the limit.
/// The decision is made before anything is stored.
/// </summary>
public sealed class CapturePolicy
{
    public const int MaxLength = 4096;
    private static readonly string[] ExclusionFormats =
        ["ExcludeClipboardContentFromMonitorProcessing", "Clipboard Viewer Ignore"];
    private readonly HashSet<string> allowed = new(StringComparer.OrdinalIgnoreCase);

    public bool Enabled { get; set; }
    public IReadOnlyCollection<string> Allowed => allowed;

    /// <summary>Sets the allowlist from text such as "code.exe, notepad". ".exe" is added when missing.</summary>
    public void SetAllowed(string list)
    {
        allowed.Clear();
        foreach (var raw in list.Split([',', ';', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var name = Path.GetFileName(raw);
            if (name.Length == 0) continue;
            allowed.Add(name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name : name + ".exe");
        }
    }

    public CaptureDecision Decide(ClipboardOffer offer)
    {
        if (!Enabled) return CaptureDecision.Paused;
        if (offer.HistoryOptOut || offer.Formats.Any(f => ExclusionFormats.Contains(f, StringComparer.OrdinalIgnoreCase)))
            return CaptureDecision.ExcludedBySource;
        if (string.IsNullOrWhiteSpace(offer.SourceExe)) return CaptureDecision.UnknownSource;
        if (!allowed.Contains(Path.GetFileName(offer.SourceExe))) return CaptureDecision.NotAllowed;
        if (string.IsNullOrWhiteSpace(offer.Text)) return CaptureDecision.NoText;
        if (offer.Text.Length > MaxLength) return CaptureDecision.TooLong;
        return CaptureDecision.Capture;
    }
}
