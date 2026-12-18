using System.Globalization;
using System.Text;

namespace FileOrganizer.Core;

/// <summary>Page is 0 for plain text files; Source is the document row the value came from (PDF/scan text).</summary>
public sealed record FieldEvidence(string Field, string Value, int Line, int Page = 0, string? Source = null);
public sealed record InvoiceReview(string File, IReadOnlyList<FieldEvidence> Evidence, IReadOnlyList<string> Problems)
{
    public bool RequiresReview => Problems.Count > 0;
    /// <summary>Sender details read from the document (see <see cref="Core.SenderKeys"/>); used only to suggest a supplier the user confirmed before.</summary>
    public IReadOnlyList<string> SenderKeys { get; init; } = [];
    /// <summary>The proposed value, or else the single distinct unconfirmed candidate. Only for review prompts such as duplicate flags, never as a proposal.</summary>
    public string? CandidateOf(string field) => ValueOf(field) ??
        (Evidence.Where(x => x.Field == field + " (candidate)").Select(x => x.Value).Distinct(StringComparer.OrdinalIgnoreCase).Take(2).ToArray() is { Length: 1 } c ? c[0] : null);
    public string? ValueOf(string field) => Evidence.Where(x => x.Field == field).Select(x => x.Value).Distinct(StringComparer.Ordinal).Take(2).ToArray() is { Length: 1 } values ? values[0] : null;
}

public static class InvoiceIntake
{
    private static readonly string[] Required = ["Supplier", "Invoice ID", "Date", "Currency", "Total"];
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    // Deliberately accepts only explicit labels. No guessing from arbitrary dates or amounts.
    public static InvoiceReview Parse(string name, string text)
    {
        if (text.Length > 100_000) throw new ArgumentException("Text exceeds supported size.");
        var evidence = new List<FieldEvidence>();
        var problems = new List<string>();
        using var reader = new StringReader(text);
        int line = 0;
        while (reader.ReadLine() is { } row)
        {
            line++;
            int colon = row.IndexOf(':');
            if (colon < 0) continue;
            string label = row[..colon].Trim();
            string? field = Required.FirstOrDefault(f => f.Equals(label, StringComparison.OrdinalIgnoreCase));
            if (field is null) continue;
            string value = row[(colon+1)..].Trim();
            if (value.Length is 0 or > 256 || value.Any(char.IsControl))
            { problems.Add(field + ": invalid value at line " + line); continue; }
            evidence.Add(new(field, value, line));
        }
        foreach (string field in Required)
        {
            var values = evidence.Where(e => e.Field == field).Select(e => e.Value).Distinct(StringComparer.Ordinal).ToArray();
            if (values.Length != 1)
            { problems.Add(field + (values.Length == 0 ? ": missing" : ": conflicting values")); continue; }
            string value = values[0];
            if (field == "Date" && !DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                problems.Add("Date: use an unambiguous YYYY-MM-DD date");
            if (field == "Currency" && (value.Length != 3 || value.Any(c => c is < 'A' or > 'Z')))
                problems.Add("Currency: expected a three-letter uppercase code; verify actual currency");
            if (field == "Total" && (!decimal.TryParse(value, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out decimal total) || total < 0))
                problems.Add("Total: expected a nonnegative decimal with no grouping or currency symbols");
        }
        return new(name, evidence.AsReadOnly(), problems.AsReadOnly());
    }

    public static IReadOnlyList<InvoiceReview> FlagConflicts(IEnumerable<InvoiceReview> input)
    {
        var rows = input.ToArray();
        var repeated = rows.Where(x => !x.RequiresReview)
            .GroupBy(x => (x.ValueOf("Supplier")!.ToUpperInvariant(), x.ValueOf("Invoice ID")!.ToUpperInvariant()))
            .Where(g => g.Count() > 1).SelectMany(g => g).ToHashSet();
        return rows.Select(x => repeated.Contains(x)
            ? x with { Problems = x.Problems.Append("Repeated supplier and invoice ID; compare source documents manually.").ToArray() }
            : x).ToArray();
    }

    public static IReadOnlyList<InvoiceReview> ReviewFolder(string folder, CancellationToken token = default)
    {
        if (!Path.IsPathFullyQualified(folder)) throw new ArgumentException("Enter a complete local folder path.");
        if (OperatingSystem.IsWindows() && folder.StartsWith(@"\\", StringComparison.Ordinal)) throw new ArgumentException("Network folders are unsupported.");
        var root = new DirectoryInfo(Path.GetFullPath(folder));
        if (!root.Exists || root.Parent is null) throw new ArgumentException("Choose an existing non-root folder.");
        for (DirectoryInfo? current = root; current is not null; current = current.Parent)
            if ((current.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Linked folders are unsupported.");
        var files = Directory.EnumerateFiles(root.FullName)
            .Where(x => Path.GetExtension(x).Equals(".txt", StringComparison.OrdinalIgnoreCase)).Take(301).ToArray();
        if (files.Length > 300) throw new ArgumentException("Review at most 300 top-level text files per batch.");
        var results = new List<InvoiceReview>();
        foreach (string file in files.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
        {
            token.ThrowIfCancellationRequested();
            string name = Path.GetFileName(file);
            try
            {
                var info = new FileInfo(file);
                if ((info.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Hidden | FileAttributes.System)) != 0)
                    throw new IOException("Linked, hidden or system file.");
                using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
                if (stream.Length > 400_000) throw new IOException("Text file exceeds byte limit.");
                var bytes = new byte[checked((int)stream.Length)];
                stream.ReadExactly(bytes);
                if (stream.ReadByte() != -1) throw new IOException("File changed during read.");
                results.Add(Parse(name, StrictUtf8.GetString(bytes).TrimStart('\uFEFF')));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or DecoderFallbackException or ArgumentException)
            { results.Add(new(name, [], ["Unreadable or unsupported: " + ex.Message])); }
        }
        return FlagConflicts(results);
    }
}
