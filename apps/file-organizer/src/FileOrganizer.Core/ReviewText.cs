using System.Globalization;
using System.Text.RegularExpressions;

namespace FileOrganizer.Core;

/// <summary>
/// The review reasons and filing problems the core reports, as keyed English templates. The core keeps producing
/// English text (its rules match on prefixes such as "Total:", and the handoff CSV is an English audit record);
/// the window maps a message back to its key and arguments with <see cref="TryParse"/> and shows the translation
/// from its own resources. A message no template matches is shown as is.
/// </summary>
public static class ReviewText
{
    /// <summary>Keys whose first argument is a field name ("Supplier", "Invoice ID", "Date", "Currency", "Total").</summary>
    public static readonly IReadOnlySet<string> FieldFirst = new HashSet<string>(StringComparer.Ordinal)
    {
        "IntakeInvalidLine", "IntakeMissing", "IntakeConflicting", "FieldManyValues", "FieldNotFound",
        "FieldOcrUnverified", "FieldPrefilled", "PassesDisagree", "OnePassOnly",
    };

    /// <summary>Keys whose first argument is itself a message to translate.</summary>
    public static readonly IReadOnlySet<string> Nested = new HashSet<string>(StringComparer.Ordinal) { "TotalNumber", "IntakeUnreadable", "DocTextUnreadable" };

    public static readonly IReadOnlyDictionary<string, string> English = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        // Text invoices (InvoiceIntake).
        ["IntakeInvalidLine"] = "{0}: invalid value at line {1}",
        ["IntakeMissing"] = "{0}: missing",
        ["IntakeConflicting"] = "{0}: conflicting values",
        ["IntakeDate"] = "Date: use an unambiguous YYYY-MM-DD date",
        ["IntakeCurrency"] = "Currency: expected a three-letter uppercase code; verify actual currency",
        ["IntakeTotal"] = "Total: expected a nonnegative decimal with no grouping or currency symbols",
        ["IntakeRepeated"] = "Repeated supplier and invoice ID; compare source documents manually.",
        ["IntakeUnreadable"] = "Unreadable or unsupported: {0}",
        // Values read from PDFs and scans (InvoiceTextExtractor).
        ["IdMayBeCut"] = "Invoice ID: '{0}' may be cut or misread; confirm.",
        ["CurrencyFromSymbol"] = "Currency: {0} was read from a currency symbol by OCR, which can confuse £, € and E; confirm.",
        ["CurrencyYen"] = "Currency: ¥ is used for both JPY and CNY; confirm.",
        ["CurrencyBareDollar"] = "Currency: '$' alone is used by USD, CAD, AUD and others; confirm.",
        ["TotalThreeDecimals"] = "Total: '{0}' could be a thousands group or a three-decimal amount; confirm the currency and amount.",
        ["TotalCreditDocument"] = "Total: the document says '{0}'; confirm the sign and amount.",
        ["TotalNoDecimals"] = "Total: '{0}' has no decimals as read by OCR, which can drop them; confirm.",
        ["TotalSumMismatch"] = "Total: subtotal {0} + tax {1} = {2}, not {3}; confirm.",
        ["TotalSplit"] = "Total: '{0}' looks split by OCR; confirm the amount.",
        ["TotalNegative"] = "Total: negative amount (credit note?); confirm.",
        ["TotalLeadingZero"] = "Total: '{0}' has a leading zero, likely a misread currency symbol; confirm.",
        ["TotalNumber"] = "Total: {0}",
        ["NumberUnclear"] = "'{0}' has an unclear number format; confirm.",
        ["NumberEitherOr"] = "'{0}' could mean {1} or {2}; confirm.",
        ["NumberUnsupported"] = "'{0}' is not a supported amount; confirm.",
        ["FieldManyValues"] = "{0}: {1} different values ({2}); confirm which applies.",
        ["SupplierNotLabeled"] = "Supplier: not labeled in the document; enter it during review.",
        ["FieldNotFound"] = "{0}: not found with a recognised label.",
        ["FieldOcrUnverified"] = "{0}: '{1}' was read by OCR and cannot be checked from its structure; confirm.",
        ["FieldPrefilled"] = "{0}: '{1}' pre-filled from OCR (both passes agree); confirm.",
        ["PassesDisagree"] = "{0}: two OCR passes read different values ({1} / {2}); confirm.",
        ["OnePassOnly"] = "{0}: only one of two OCR passes read a value ({1}); confirm.",
        ["DateTwoDigitYear"] = "Date: two-digit year; confirm the date.",
        ["DateAmbiguous"] = "Date: '{0}' could be day-first or month-first; confirm or set the date convention.",
        ["DateInvalid"] = "Date: '{0}' is not a valid calendar date.",
        // Whole documents (InvoiceReconciliation).
        ["DocExactDuplicate"] = "Repeated byte fingerprint; verify copies. No file is selected for deletion.",
        ["DocIdentityConflict"] = "Repeated supplier and invoice ID with different fingerprints.",
        ["DocSameInvoice"] = "Same invoice ID, date and total as another file with different bytes (for example the PDF and a scan of it); keep one.",
        ["DocSkippedSpecial"] = "Skipped linked, hidden, system or offline file.",
        ["DocUnsupportedType"] = "Unsupported file type; not read.",
        ["DocTooLarge"] = "File exceeds 64 MiB fingerprint limit.",
        ["DocBudgetExhausted"] = "Batch read budget exhausted; not read.",
        ["DocTextUnreadable"] = "Document text unreadable: {0}",
        ["DocChangedWhileReading"] = "File changed while its text was read; scan again.",
        ["DocTextTooLong"] = "Text exceeds parser limit; fingerprint only.",
        ["DocNoExtraction"] = "PDF/image extraction not supported yet; fingerprint only.",
        ["DocInvalidText"] = "Invalid UTF-8 or text exceeds parser limit; fingerprint only.",
        ["DocUnreadableOrChanged"] = "Unreadable or changed during scan: {0}",
        // Confirmed values and filing (InvoiceFiling).
        ["ValidateSupplier"] = "Supplier: enter the supplier name (up to 120 characters).",
        ["ValidateInvoiceId"] = "Invoice ID: enter the invoice number (up to 60 characters).",
        ["ValidateDate"] = "Date: use YYYY-MM-DD, for example 2026-03-04.",
        ["ValidateCurrency"] = "Currency: use a three-letter code such as EUR or USD.",
        ["ValidateTotal"] = "Total: use digits with a dot for decimals and no grouping, for example 1190.00 (negative for credit notes).",
        ["FilingGone"] = "The file is no longer in the folder.",
        ["FilingChanged"] = "The file changed after it was read; scan again.",
        ["FilingSameName"] = "Same name as {0}: probably the same invoice twice. Keep one; nothing is filed for these.",
        ["FilingAlreadyFiled"] = "A file with this name is already filed.",
        // Errors the core raises, and recovery details (MoveJournal, Logic, filing, scanning, Windows document text).
        ["ErrANewerBatchStillHasFiles"] = "A newer batch still has files to restore. Undo batches newest first.",
        ["ErrAnInterruptedBatchNeedsRecoveryReview"] = "An interrupted batch needs recovery. Review the last batch before organizing more files.",
        ["ErrChooseALocalFixedDriveFolder"] = "Choose a local fixed-drive folder.",
        ["ErrChooseAnExistingFolderNotA"] = "Choose an existing folder, not a drive root.",
        ["ErrChooseAnExistingNonRootFolder"] = "Choose an existing non-root folder.",
        ["ErrChooseAtMostFiles"] = "Choose at most {0} top-level files per batch.",
        ["ErrConflictInPreviewSkipped"] = "Conflict in preview; skipped.",
        ["ErrCorruptJournalNoRecoveryFilesChanged"] = "Corrupt journal. No recovery files changed.",
        ["ErrCouldNotReadText"] = "Could not read document text: {0}",
        ["ErrDestinationAlreadyExists"] = "Destination already exists.",
        ["ErrDoNotOrganizeTheApplicationJournal"] = "Do not organize the application journal.",
        ["ErrDocumentTextExceedsSupportedSize"] = "Document text exceeds supported size.",
        ["ErrEmptyJournalEntry"] = "Empty journal entry.",
        ["ErrEnterACompleteFolderPath"] = "Enter a complete folder path.",
        ["ErrEnterACompleteLocalFolderPath"] = "Enter a complete local folder path.",
        ["ErrEnterACompletePathEndingIn"] = "Enter a complete path ending in .csv.",
        ["ErrFileChangedBeforeRead"] = "File changed before read.",
        ["ErrFileChangedDuringRead"] = "File changed during read.",
        ["ErrFileChangedIsInaccessibleOrIs"] = "File changed, is inaccessible, or is not a regular supported file.",
        ["ErrFileGrewDuringRead"] = "File grew during read.",
        ["ErrFileMetadataChangedDuringRead"] = "File metadata changed during read.",
        ["ErrFileOrDestinationChangedAfterPreview"] = "File or destination changed after preview.",
        ["ErrInvalidFilingTarget"] = "Invalid filing target.",
        ["ErrInvalidJournalEntry"] = "Invalid journal entry.",
        ["ErrInvalidOutputFilename"] = "Invalid output filename.",
        ["ErrJournalChangedInspectRecoveryAgain"] = "Journal changed. Inspect recovery again.",
        ["ErrJournalChangedInspectTheLatestBatch"] = "Journal changed. Inspect the latest batch again.",
        ["ErrJournalEntryExceedsLimit"] = "Journal entry exceeds limit.",
        ["ErrJournalRequiresAnAbsolutePath"] = "Journal requires an absolute path.",
        ["ErrJunctionsAndSymbolicLinksAreNot"] = "Junctions and symbolic links are not supported.",
        ["ErrLinkedFoldersAreUnsupported"] = "Linked folders are unsupported.",
        ["ErrLinkedHiddenOrSystemFile"] = "Linked, hidden or system file.",
        ["ErrLinkedJournalEntry"] = "Linked journal entry.",
        ["ErrLinkedJournalLock"] = "Linked journal lock.",
        ["ErrMoveIsOutsideSelectedFolderOr"] = "Move is outside selected folder or category.",
        ["ErrNetworkFoldersAreUnsupported"] = "Network folders are unsupported.",
        ["ErrNoBatchToRecover"] = "No batch to recover.",
        ["ErrNoWindowsOCRLanguageIsInstalled"] = "No Windows OCR language is installed.",
        ["ErrPasswordProtectedPDF"] = "Password-protected PDF.",
        ["ErrReportAlreadyExistsChooseANew"] = "Report already exists. Choose a new filename.",
        ["ErrReviewAtMost300TopLevel"] = "Review at most 300 top-level text files per batch.",
        ["ErrSystemClockMovedBackwardsReviewJournal"] = "System clock moved backwards. Review journal history before continuing.",
        ["ErrTextExceedsSupportedSize"] = "Text exceeds supported size.",
        ["ErrTextFileExceedsByteLimit"] = "Text file exceeds byte limit.",
        ["ErrUnrecognizedJournalFolderInspectManually"] = "Unrecognized journal folder; inspect manually.",
        ["ErrUnsafeDestinationFolder"] = "Unsafe destination folder.",
        ["ErrUnsupportedFileType"] = "Unsupported file type.",
        ["RecoveryBothPathsExistNothingWillBe"] = "Both paths exist; nothing will be overwritten.",
        ["RecoveryDestinationMatchesJournalOriginalPathIs"] = "Destination matches journal; original path is free.",
        ["RecoveryMissingOrChangedFileReviewManually"] = "Missing or changed file; review manually.",
        ["RecoveryOriginalIsPresentAndVerified"] = "Original is present and verified.",
    };

    public static string Format(string key, params object?[] args) =>
        string.Format(CultureInfo.InvariantCulture, English[key], args);

    private static readonly Regex Placeholder = new(@"\{(\d+)\}", RegexOptions.CultureInvariant);

    private static readonly (string Key, Regex Pattern, int Literal, int[] Order)[] Patterns = English.Select(p =>
    {
        var parts = Placeholder.Split(p.Value); // literal, index, literal, index, ...
        var order = new List<int>();
        var pattern = new System.Text.StringBuilder("^");
        int literal = 0;
        for (int i = 0; i < parts.Length; i++)
        {
            if (i % 2 == 0) { pattern.Append(Regex.Escape(parts[i])); literal += parts[i].Length; }
            else { order.Add(int.Parse(parts[i], CultureInfo.InvariantCulture)); pattern.Append("(.*?)"); }
        }
        return (p.Key, new Regex(pattern.Append('$').ToString(), RegexOptions.Singleline | RegexOptions.CultureInvariant), literal, order.ToArray());
    }).ToArray();

    /// <summary>
    /// Finds the template that produced <paramref name="message"/>. When several match ("Total: {0}" matches every
    /// total message), the one with the most fixed text wins. An argument that itself contains the text separating two
    /// placeholders (for example " / " in "({1} / {2})") is split at its first occurrence; the translated line then
    /// still shows every character, only divided differently.
    /// </summary>
    public static bool TryParse(string message, out string key, out string[] args)
    {
        key = ""; args = [];
        int best = -1;
        foreach (var (k, pattern, literal, order) in Patterns)
        {
            if (literal <= best) continue;
            var m = pattern.Match(message);
            if (!m.Success) continue;
            var values = new string[order.Length == 0 ? 0 : order.Max() + 1];
            for (int i = 0; i < order.Length; i++) values[order[i]] = m.Groups[i + 1].Value;
            (key, args, best) = (k, values, literal);
        }
        return best >= 0;
    }
}
