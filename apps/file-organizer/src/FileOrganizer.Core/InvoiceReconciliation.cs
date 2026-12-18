using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace FileOrganizer.Core;

public sealed record InvoiceDocument(InvoiceReview Review, long? Length, string? Sha256,
    bool ExactDuplicate = false, bool IdentityConflict = false, bool SameInvoiceOtherFile = false)
{
    public bool RequiresReview => Review.RequiresReview || ExactDuplicate || IdentityConflict || SameInvoiceOtherFile;
    public string Status => RequiresReview ? "REVIEW_REQUIRED" : "PARSED_UNVERIFIED";
    public IEnumerable<string> Issues()
    {
        foreach (string problem in Review.Problems) yield return problem;
        if (ExactDuplicate) yield return "Repeated byte fingerprint; verify copies. No file is selected for deletion.";
        if (IdentityConflict) yield return "Repeated supplier and invoice ID with different fingerprints.";
        if (SameInvoiceOtherFile) yield return "Same invoice ID, date and total as another file with different bytes (for example the PDF and a scan of it); keep one.";
    }
}

public sealed record InvoiceBatch(string Root, DateTimeOffset CapturedAt, IReadOnlyList<InvoiceDocument> Documents)
{
    public int ReviewCount => Documents.Count(x => x.RequiresReview);
    public int DuplicateCount => Documents.Count(x => x.ExactDuplicate);
    public int ConflictCount => Documents.Count(x => x.IdentityConflict);
}

// Read-only snapshot of a bounded, explicitly selected local invoice inbox.
// Text parsing is deliberately limited to explicit labels; PDFs/images are
// fingerprinted but not parsed. No invoice is automatically approved or totaled.
public static class InvoiceReconciliation
{
    public const int MaxFiles = 300;
    public const long MaxFileBytes = 64L * 1024 * 1024;
    public const long MaxBatchBytes = 512L * 1024 * 1024;
    private const int MaxTextBytes = 400_000;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly HashSet<string> FingerprintExtensions = new(StringComparer.OrdinalIgnoreCase)
    { ".txt", ".pdf", ".jpg", ".jpeg", ".png", ".tif", ".tiff", ".bmp", ".webp", ".heic" };

    private static InvoiceDocument Problem(string name, string reason, long? length = null, string? hash = null) =>
        new(new InvoiceReview(name, [], [reason]), length, hash);

    public static InvoiceBatch Scan(string folder, CancellationToken token = default) => Scan(folder, null, token);

    /// <param name="readDocument">Optional local text reader for PDFs and images (the Windows app supplies Windows OCR).
    /// Called only after the file was fingerprinted; the file must be unchanged afterwards or the result is discarded.</param>
    public static InvoiceBatch Scan(string folder, Func<string, CancellationToken, InvoiceReview>? readDocument, CancellationToken token = default)
    {
        string root = Organizer.ValidRoot(folder);
        DateTimeOffset captured = DateTimeOffset.UtcNow;
        string[] files = Directory.EnumerateFiles(root).Take(MaxFiles + 1).ToArray();
        if (files.Length > MaxFiles) throw new ArgumentException($"Choose at most {MaxFiles} top-level files per batch.");
        var documents = new List<InvoiceDocument>(files.Length);
        long remaining = MaxBatchBytes;
        foreach (string path in files.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ThenBy(x => x, StringComparer.Ordinal))
        {
            token.ThrowIfCancellationRequested();
            Organizer.ValidRoot(root);
            documents.Add(Read(path, ref remaining, readDocument, token));
        }
        // Hash plus length is a strong fingerprint, not proof of invoice identity.
        var copies = documents.Where(x => x.Sha256 is not null)
            .GroupBy(x => (x.Sha256, x.Length)).Where(g => g.Count() > 1)
            .SelectMany(g => g).ToHashSet();
        var conflicts = documents.Where(x => x.Sha256 is not null &&
                x.Review.ValueOf("Supplier") is not null && x.Review.ValueOf("Invoice ID") is not null)
            .GroupBy(x => (x.Review.ValueOf("Supplier")!.ToUpperInvariant(),
                           x.Review.ValueOf("Invoice ID")!.ToUpperInvariant()))
            .Where(g => g.Select(x => (x.Sha256, x.Length)).Distinct().Skip(1).Any())
            .SelectMany(g => g).ToHashSet();
        // The same invoice arriving twice as different files (PDF plus a scan, or re-sent with new metadata).
        // Measured in the app: on a scan only one of two OCR passes read the ID, so the flag (a review prompt, never
        // a deletion) also uses single unconfirmed candidates.
        var sameInvoice = documents.Where(x => x.Sha256 is not null && x.Review.CandidateOf("Invoice ID") is not null &&
                x.Review.CandidateOf("Date") is not null && x.Review.CandidateOf("Total") is not null)
            .GroupBy(x => (x.Review.CandidateOf("Invoice ID")!.ToUpperInvariant(), x.Review.CandidateOf("Date"), x.Review.CandidateOf("Total")))
            .Where(g => g.Select(x => (x.Sha256, x.Length)).Distinct().Skip(1).Any())
            .SelectMany(g => g).ToHashSet();
        var reviewed = documents.Select(x => x with
        { ExactDuplicate = copies.Contains(x), IdentityConflict = conflicts.Contains(x), SameInvoiceOtherFile = sameInvoice.Contains(x) }).ToArray();
        return new(root, captured, Array.AsReadOnly(reviewed));
    }

    private static InvoiceDocument Read(string path, ref long remaining, Func<string, CancellationToken, InvoiceReview>? readDocument, CancellationToken token)
    {
        string name = Path.GetFileName(path);
        long? length = null;
        try
        {
            var info = new FileInfo(path);
            if ((info.Attributes & (Organizer.Excluded | FileAttributes.Offline | FileAttributes.Directory)) != 0)
                return Problem(name, "Skipped linked, hidden, system or offline file.");
            length = info.Length;
            DateTime modified = info.LastWriteTimeUtc;
            string extension = Path.GetExtension(name);
            if (!FingerprintExtensions.Contains(extension))
                return Problem(name, "Unsupported file type; not read.", length);
            if (length.Value > MaxFileBytes)
                return Problem(name, "File exceeds 64 MiB fingerprint limit.", length);
            if (length.Value > remaining)
                return Problem(name, "Batch read budget exhausted; not read.", length);
            // Charge attempted reads too; partial failures cannot bypass the budget.
            remaining -= length.Value;
            bool parseText = extension.Equals(".txt", StringComparison.OrdinalIgnoreCase) && length.Value <= MaxTextBytes;
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length != length.Value) throw new IOException("File changed before read.");
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            byte[] buffer = new byte[64 * 1024];
            byte[]? text = parseText ? new byte[checked((int)length.Value)] : null;
            long read = 0;
            while (read < length.Value)
            {
                token.ThrowIfCancellationRequested();
                int count = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, length.Value - read));
                if (count == 0) throw new IOException("File changed during read.");
                hash.AppendData(buffer, 0, count);
                if (text is not null) Buffer.BlockCopy(buffer, 0, text, checked((int)read), count);
                read += count;
            }
            if (stream.ReadByte() != -1) throw new IOException("File grew during read.");
            info.Refresh();
            if (!info.Exists || info.Length != length.Value || info.LastWriteTimeUtc != modified ||
                (info.Attributes & (Organizer.Excluded | FileAttributes.Offline | FileAttributes.Directory)) != 0)
                throw new IOException("File metadata changed during read.");
            string fingerprint = Convert.ToHexString(hash.GetHashAndReset());
            if (text is null && readDocument is not null && !extension.Equals(".txt", StringComparison.OrdinalIgnoreCase))
            {
                InvoiceReview review;
                try { review = readDocument(path, token) with { File = name }; }
                catch (IOException ex) { return Problem(name, "Document text unreadable: " + ex.Message, length, fingerprint); }
                info.Refresh();
                if (!info.Exists || info.Length != length.Value || info.LastWriteTimeUtc != modified)
                    return Problem(name, "File changed while its text was read; scan again.", length, fingerprint);
                return new(review, length, fingerprint);
            }
            if (text is null)
                return Problem(name, extension.Equals(".txt", StringComparison.OrdinalIgnoreCase)
                    ? "Text exceeds parser limit; fingerprint only."
                    : "PDF/image extraction not supported yet; fingerprint only.", length, fingerprint);
            try
            {
                return new(InvoiceIntake.Parse(name, StrictUtf8.GetString(text).TrimStart('\uFEFF')), length, fingerprint);
            }
            catch (ArgumentException)
            {
                return Problem(name, "Invalid UTF-8 or text exceeds parser limit; fingerprint only.", length, fingerprint);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return Problem(name, "Unreadable or changed during scan: " + ex.GetType().Name, length);
        }
    }
}

public static class ReconciliationCsv
{
    private static readonly string[] Fields = ["Supplier", "Invoice ID", "Date", "Currency", "Total"];

    // Every value is quoted; dangerous leading characters (including those after
    // whitespace/control/format characters) are neutralized for common spreadsheets.
    // CSV is for review, not an approved accounting import.
    internal static string Cell(string? value)
    {
        string text = value ?? "";
        // A plain signed decimal such as -45.00 is a number to a spreadsheet, not a formula; keep it importable.
        if (text.Length is > 0 and < 40 && text[0] == '-' && text.Skip(1).All(c => char.IsAsciiDigit(c) || c == '.') && text.Count(c => c == '.') <= 1 && char.IsAsciiDigit(text[^1]))
            return "\"" + text + "\"";
        int first = 0;
        while (first < text.Length && (char.IsWhiteSpace(text[first]) || char.IsControl(text[first]) ||
               char.GetUnicodeCategory(text[first]) == UnicodeCategory.Format)) first++;
        if ((text.Length > 0 && text[0] is '\t' or '\r' or '\n') ||
            (first < text.Length && "=+-@\uFF1D\uFF0B\uFF0D\uFF20".Contains(text[first])))
            text = "'" + text;
        return "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }

    public static void Write(InvoiceBatch batch, TextWriter writer)
    {
        void Row(IEnumerable<string?> values) => writer.Write(string.Join(",", values.Select(Cell)) + "\r\n");
        Row(["file", "snapshot_utc", "status", "size_bytes", "sha256", "exact_fingerprint_duplicate", "identity_conflict",
            "proposed_supplier", "proposed_invoice_id", "proposed_date", "proposed_currency", "proposed_total",
            "source_line_evidence", "review_reasons", "same_invoice_other_file"]);
        string timestamp = batch.CapturedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
        foreach (var doc in batch.Documents)
        {
            var values = new List<string?>
            {
                doc.Review.File, timestamp, doc.Status, doc.Length?.ToString(CultureInfo.InvariantCulture),
                doc.Sha256, doc.ExactDuplicate ? "yes" : "no", doc.IdentityConflict ? "yes" : "no"
            };
            values.AddRange(Fields.Select(doc.Review.ValueOf));
            values.Add(string.Join(" | ", doc.Review.Evidence.Select(e =>
                (e.Page > 0 ? $"p{e.Page.ToString(CultureInfo.InvariantCulture)} " : "") +
                $"L{e.Line.ToString(CultureInfo.InvariantCulture)} {e.Field}: {e.Value}" + (e.Source is { } s && s != e.Value ? $" [{s}]" : ""))));
            values.Add(string.Join(" | ", doc.Issues()));
            values.Add(doc.SameInvoiceOtherFile ? "yes" : "no");
            Row(values);
        }
    }

    // Only invoked after explicit user approval. Write a new file via a temporary
    // sibling; never overwrite an existing report, never alter any source invoice.
    public static string SaveNew(InvoiceBatch batch, string destination) => SaveNewCsv(destination, writer => Write(batch, writer));

    internal static string SaveNewCsv(string destination, Action<TextWriter> write)
    {
        if (!Path.IsPathFullyQualified(destination) ||
            !Path.GetExtension(destination).Equals(".csv", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Enter a complete path ending in .csv.");
        string output = Path.GetFullPath(destination);
        string folder = Organizer.ValidRoot(Path.GetDirectoryName(output)!);
        string name = Path.GetFileName(output);
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.Contains(':'))
            throw new ArgumentException("Invalid output filename.");
        output = Path.Combine(folder, name);
        if (File.Exists(output) || Directory.Exists(output)) throw new IOException("Report already exists. Choose a new filename.");
        string temporary = Path.Combine(folder, ".invoice-report-" + Guid.NewGuid().ToString("N") + ".tmp");
        bool created = false;
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                using (var writer = new StreamWriter(stream, new UTF8Encoding(true), 4096, leaveOpen: true))
                    write(writer);
                stream.Flush(flushToDisk: true);
            }
            Organizer.ValidRoot(folder);
            File.Move(temporary, output, overwrite: false);
            created = false;
            return output;
        }
        finally
        {
            if (created)
            {
                try { File.Delete(temporary); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
        }
    }
}
