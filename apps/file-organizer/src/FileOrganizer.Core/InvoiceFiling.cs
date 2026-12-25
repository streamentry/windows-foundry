using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace FileOrganizer.Core;

/// <summary>Invoice values the user confirmed (pre-filled values accepted as shown, or edited) for one scanned file.</summary>
public sealed record ConfirmedInvoice(string File, string Sha256, string Supplier, string InvoiceId, string Date, string Currency, string Total, bool Edited);

public sealed record FilingPlan(MovePlan Moves, IReadOnlyDictionary<string, string> Problems);

/// <summary>
/// Turns confirmed invoices into a monthly handoff: a proposed name <c>Filed\YYYY-MM\YYYY-MM-DD Supplier InvoiceID.ext</c>,
/// moved only through the write-ahead <see cref="MoveJournal"/> (undoable, never overwriting), and a CSV listing every
/// file of the batch, including the ones that were not confirmed.
/// </summary>
public static partial class InvoiceFiling
{
    public const string Folder = "Filed";
    private const int MaxSupplier = 60, MaxId = 40;

    /// <summary>Problems with values the user typed or accepted; empty when they can be filed.</summary>
    public static IReadOnlyList<string> Validate(string supplier, string invoiceId, string date, string currency, string total)
    {
        var problems = new List<string>();
        static bool Bad(string s) => s.Any(char.IsControl);
        if (string.IsNullOrWhiteSpace(supplier) || supplier.Trim().Length > 120 || Bad(supplier)) problems.Add(ReviewText.Format("ValidateSupplier"));
        if (string.IsNullOrWhiteSpace(invoiceId) || invoiceId.Trim().Length > 60 || Bad(invoiceId)) problems.Add(ReviewText.Format("ValidateInvoiceId"));
        if (!DateOnly.TryParseExact(date.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed) || parsed.Year is < 1990 or > 2100)
            problems.Add(ReviewText.Format("ValidateDate"));
        string code = currency.Trim();
        if (code.Length != 3 || code.Any(c => c is < 'A' or > 'Z')) problems.Add(ReviewText.Format("ValidateCurrency"));
        if (!decimal.TryParse(total.Trim(), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _))
            problems.Add(ReviewText.Format("ValidateTotal"));
        return problems;
    }

    /// <summary>
    /// The value shown in the confirm form: the proposal, else the single candidate. A total such as "-45.00 EUR" is
    /// shown as "-45.00", and a currency code written next to the total fills an empty currency. Still only a pre-fill:
    /// nothing is filed until the user confirms it.
    /// </summary>
    public static string? Prefill(InvoiceReview review, string field)
    {
        string? total = review.ValueOf("Total") ?? review.CandidateOf("Total");
        string? value = review.ValueOf(field) ?? review.CandidateOf(field);
        if (field == "Total" && value is not null && PlainAmount().Match(value) is { Success: true } amount) return amount.Groups["n"].Value;
        if (field == "Currency" && value is null && total is not null && PlainAmount().Match(total) is { Success: true } t && t.Groups["c"].Success)
            return t.Groups["c"].Value;
        return value;
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"^\s*(?<n>-?\d+(?:\.\d+)?)\s*(?<c>[A-Z]{3})?\s*$", System.Text.RegularExpressions.RegexOptions.CultureInvariant)]
    private static partial System.Text.RegularExpressions.Regex PlainAmount();

    private static string Clean(string value, int max)
    {
        var sb = new StringBuilder(value.Length);
        foreach (char c in value.Trim())
        {
            char safe = char.IsControl(c) || Path.GetInvalidFileNameChars().Contains(c) || c is ':' or '/' or '\\' ? '-' : c;
            if (char.IsWhiteSpace(safe)) safe = ' ';
            if (safe == ' ' && (sb.Length == 0 || sb[^1] == ' ')) continue;
            sb.Append(safe);
        }
        string text = sb.ToString();
        if (text.Length > max) text = text[..max];
        return text.TrimEnd(' ', '.', '-');
    }

    public static string ProposedRelative(ConfirmedInvoice invoice)
    {
        string date = invoice.Date.Trim();
        string name = $"{date} {Clean(invoice.Supplier, MaxSupplier)} {Clean(invoice.InvoiceId, MaxId)}".TrimEnd() + Path.GetExtension(invoice.File).ToLowerInvariant();
        return Path.Combine(Folder, date[..7], name);
    }

    /// <summary>Validates a journal target and returns its absolute path. Only <c>Filed\YYYY-MM\name</c> with the source's extension is accepted.</summary>
    internal static string TargetPath(string root, string target, string sourceName)
    {
        string[] parts = target.Split(Path.DirectorySeparatorChar);
        if (Path.IsPathRooted(target) || parts.Length != 3 || !parts[0].Equals(Folder, Organizer.PathComparison) ||
            !DateOnly.TryParseExact(parts[1] + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _) ||
            parts[2].Length is 0 or > 200 || parts[2].IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || parts[2].Contains(':') ||
            parts[2].EndsWith(' ') || parts[2].EndsWith('.') ||
            !Path.GetExtension(parts[2]).Equals(Path.GetExtension(sourceName), StringComparison.OrdinalIgnoreCase))
            throw new IOException(ReviewText.Format("ErrInvalidFilingTarget"));
        string folder = Path.Combine(root, parts[0]), month = Path.Combine(folder, parts[1]);
        if (Organizer.UnsafeDirectory(folder) || Organizer.UnsafeDirectory(month)) throw new IOException(ReviewText.Format("ErrUnsafeDestinationFolder"));
        string full = Path.GetFullPath(Path.Combine(month, parts[2]));
        if (!full.StartsWith(month + Path.DirectorySeparatorChar, Organizer.PathComparison)) throw new IOException(ReviewText.Format("ErrInvalidFilingTarget"));
        return full;
    }

    /// <summary>
    /// Plans the moves. A file is held back (conflict, with a reason) when its values are invalid, it changed since it
    /// was read, its name is already taken in the folder, or another confirmed file would get the same name (usually the
    /// same invoice twice, for example a PDF and its scan).
    /// </summary>
    public static FilingPlan Plan(string folder, IReadOnlyList<ConfirmedInvoice> confirmed)
    {
        string root = Organizer.ValidRoot(folder);
        var problems = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var proposed = new List<(ConfirmedInvoice Invoice, string Destination)>();
        foreach (var invoice in confirmed)
        {
            var invalid = Validate(invoice.Supplier, invoice.InvoiceId, invoice.Date, invoice.Currency, invoice.Total);
            if (invalid.Count > 0) { problems[invoice.File] = string.Join(" ", invalid); continue; }
            proposed.Add((invoice, Path.Combine(root, ProposedRelative(invoice))));
        }
        // Compared without the extension: a PDF and a PNG scan of the same invoice get the same name apart from it.
        var taken = proposed.GroupBy(p => Path.ChangeExtension(p.Destination, null), StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1)
            .ToDictionary(g => g.Key, g => g.Select(p => p.Invoice.File).ToArray(), StringComparer.OrdinalIgnoreCase);
        var items = new List<PlannedMove>();
        foreach (var (invoice, destination) in proposed)
        {
            string source = Path.Combine(root, invoice.File);
            var info = new FileInfo(source);
            string? reason = null;
            // A file that exists but is hidden, system, linked or not on this PC is skipped with its own reason; only a
            // missing file is reported as gone.
            if (!info.Exists || (info.Attributes & FileAttributes.Directory) != 0) reason = ReviewText.Format("FilingGone");
            else if ((info.Attributes & (Organizer.Excluded | Organizer.NotLocal)) != 0) reason = ReviewText.Format("DocSkippedSpecial");
            else if (!Hash(source).Equals(invoice.Sha256, StringComparison.OrdinalIgnoreCase)) reason = ReviewText.Format("FilingChanged");
            else if (taken.TryGetValue(Path.ChangeExtension(destination, null), out var others))
                reason = ReviewText.Format("FilingSameName", string.Join(", ", others.Where(o => o != invoice.File)));
            else if (File.Exists(destination) || Directory.Exists(destination)) reason = ReviewText.Format("FilingAlreadyFiled");
            if (reason is not null) problems[invoice.File] = reason;
            items.Add(new(source, destination, info.Exists ? info.Length : 0, info.Exists ? info.LastWriteTimeUtc : default, reason is not null));
        }
        return new(new(root, items.AsReadOnly()), problems);
    }

    private static string Hash(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    /// <summary>
    /// Handoff CSV for the whole batch: confirmed values with original and filed names, and every other file with the
    /// reason it was not filed. Written as a new file; values are for review, not an approved accounting import.
    /// </summary>
    public static void WriteHandoff(InvoiceBatch batch, IReadOnlyList<ConfirmedInvoice> confirmed, IReadOnlyList<MoveResult> filed,
        IReadOnlyDictionary<string, string> problems, TextWriter writer)
    {
        void Row(IEnumerable<string?> values) => writer.Write(string.Join(",", values.Select(ReconciliationCsv.Cell)) + "\r\n");
        Row(["original_file", "status", "supplier", "invoice_id", "invoice_date", "currency", "total", "values", "filed_as", "sha256", "note"]);
        var byFile = confirmed.ToDictionary(c => c.File, StringComparer.OrdinalIgnoreCase);
        var moved = filed.Where(f => f.Moved).ToDictionary(f => f.File, f => f.Message, StringComparer.OrdinalIgnoreCase);
        var failed = filed.Where(f => !f.Moved).ToDictionary(f => f.File, f => f.Message, StringComparer.OrdinalIgnoreCase);
        foreach (var doc in batch.Documents)
        {
            string file = doc.Review.File;
            if (byFile.TryGetValue(file, out var c))
            {
                bool isFiled = moved.ContainsKey(file);
                string status = isFiled ? "FILED" : "CONFIRMED_NOT_FILED";
                string? note = isFiled ? null : problems.GetValueOrDefault(file) ?? failed.GetValueOrDefault(file);
                Row([file, status, c.Supplier.Trim(), c.InvoiceId.Trim(), c.Date.Trim(), c.Currency.Trim(), c.Total.Trim(), c.Edited ? "edited by user" : "confirmed as read",
                    moved.GetValueOrDefault(file), c.Sha256, note]);
            }
            else
            {
                Row([file, "NOT_CONFIRMED", null, null, null, null, null, null, null, doc.Sha256, string.Join(" | ", doc.Issues())]);
            }
        }
    }

    public static string SaveHandoff(InvoiceBatch batch, IReadOnlyList<ConfirmedInvoice> confirmed, IReadOnlyList<MoveResult> filed,
        IReadOnlyDictionary<string, string> problems, string destination) =>
        ReconciliationCsv.SaveNewCsv(destination, writer => WriteHandoff(batch, confirmed, filed, problems, writer));
}
