using System.Security.Cryptography;
using FileOrganizer.Core;
using Xunit;

namespace FileOrganizer.Tests;

public sealed class InvoiceFilingTests : IDisposable
{
    private readonly string sandbox = Directory.CreateTempSubdirectory("foundry-filing-").FullName;
    private string Inbox => Path.Combine(sandbox, "inbox");
    private string Store => Path.Combine(sandbox, "journal");
    public InvoiceFilingTests() => Directory.CreateDirectory(Inbox);
    public void Dispose() => Directory.Delete(sandbox, true);

    private ConfirmedInvoice Make(string file, string content, string supplier = "Contoso Ltd", string id = "INV-7", string date = "2026-03-04", string total = "1190.00", bool edited = false)
    {
        string path = Path.Combine(Inbox, file);
        File.WriteAllText(path, content);
        return new(file, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))), supplier, id, date, "EUR", total, edited);
    }

    [Theory]
    [InlineData("Contoso", "INV-1", "2026-03-04", "EUR", "1190.00", 0)]
    [InlineData("Contoso", "INV-1", "2026-03-04", "EUR", "-25.50", 0)] // credit note
    [InlineData("", "INV-1", "2026-03-04", "EUR", "1190.00", 1)]
    [InlineData("Contoso", "", "2026-03-04", "EUR", "1190.00", 1)]
    [InlineData("Contoso", "INV-1", "03/04/2026", "EUR", "1190.00", 1)]
    [InlineData("Contoso", "INV-1", "2026-02-30", "EUR", "1190.00", 1)]
    [InlineData("Contoso", "INV-1", "2026-03-04", "€", "1190.00", 1)]
    [InlineData("Contoso", "INV-1", "2026-03-04", "eur", "1,190.00", 2)]
    public void ValidatesConfirmedValues(string supplier, string id, string date, string currency, string total, int problems) =>
        Assert.Equal(problems, InvoiceFiling.Validate(supplier, id, date, currency, total).Count);

    [Fact]
    public void PrefillTidiesTotalsButNeverInventsValues()
    {
        var credit = new InvoiceReview("c.pdf", [new("Total (candidate)", "-45.00 EUR", 5, 1, "Total: -45.00 EUR"), new("Invoice ID (candidate)", "CN-118", 3, 1)], ["credit note"]);
        Assert.Equal("-45.00", InvoiceFiling.Prefill(credit, "Total"));
        Assert.Equal("EUR", InvoiceFiling.Prefill(credit, "Currency"));
        Assert.Equal("CN-118", InvoiceFiling.Prefill(credit, "Invoice ID"));
        Assert.Null(InvoiceFiling.Prefill(credit, "Supplier"));
        var grouped = new InvoiceReview("g.pdf", [new("Total (candidate)", "1.190,00", 4, 1)], ["ambiguous"]);
        Assert.Equal("1.190,00", InvoiceFiling.Prefill(grouped, "Total")); // left for the user, not reinterpreted
        Assert.Null(InvoiceFiling.Prefill(grouped, "Currency"));
        var twoTotals = new InvoiceReview("t.pdf", [new("Total (candidate)", "10.00", 4, 1), new("Total (candidate)", "12.00", 5, 1)], ["two totals"]);
        Assert.Null(InvoiceFiling.Prefill(twoTotals, "Total"));
    }

    [Fact]
    public void ProposedNameIsSafeAndSortsByDate()
    {
        var invoice = new ConfirmedInvoice("scan 1.PDF", "", "ACME / Sons: Ltd.", "INV#7?", "2026-03-04", "EUR", "1.00", false);
        Assert.Equal(Path.Combine("Filed", "2026-03", "2026-03-04 ACME - Sons- Ltd INV#7.pdf"), InvoiceFiling.ProposedRelative(invoice));
        var longName = invoice with { Supplier = new string('x', 300), InvoiceId = "A\tB" };
        string name = Path.GetFileName(InvoiceFiling.ProposedRelative(longName));
        Assert.True(name.Length < 120);
        Assert.Equal(-1, name.IndexOfAny(Path.GetInvalidFileNameChars()));
    }

    [Fact]
    public void FilesThroughJournalAndUndoRestoresOriginalNames()
    {
        var a = Make("scan_0042.pdf", "invoice a");
        var b = Make("mail-attachment.txt", "invoice b", supplier: "Fabrikam", id: "F-99", date: "2026-02-28", edited: true);
        var plan = InvoiceFiling.Plan(Inbox, [a, b]);
        Assert.Empty(plan.Problems);
        var journal = new MoveJournal(Store);
        var results = journal.Apply(plan.Moves);
        Assert.All(results, r => Assert.True(r.Moved, r.Message));
        string filedA = Path.Combine(Inbox, "Filed", "2026-03", "2026-03-04 Contoso Ltd INV-7.pdf");
        Assert.Equal("invoice a", File.ReadAllText(filedA));
        Assert.Equal("invoice b", File.ReadAllText(Path.Combine(Inbox, "Filed", "2026-02", "2026-02-28 Fabrikam F-99.txt")));
        Assert.False(File.Exists(Path.Combine(Inbox, "scan_0042.pdf")));

        var batch = Assert.IsType<RecoveryBatch>(journal.InspectLatest(Inbox));
        Assert.Equal(2, batch.CanRestore);
        Assert.Contains(batch.Entries, e => e.Destination == Path.Combine("Filed", "2026-03", "2026-03-04 Contoso Ltd INV-7.pdf"));
        var undone = journal.UndoLatest(Inbox, batch.Id);
        Assert.Equal(0, undone.CanRestore + undone.NeedsReview);
        Assert.Equal("invoice a", File.ReadAllText(Path.Combine(Inbox, "scan_0042.pdf")));
        Assert.False(File.Exists(filedA));
    }

    [Fact]
    public void HoldsBackSameInvoiceTwiceChangedFilesAndTakenNames()
    {
        var pdf = Make("a.pdf", "pdf bytes");
        var scan = Make("a-scan.png", "png bytes");        // same values: the same invoice as a PDF and a scan
        var changed = Make("b.pdf", "before", id: "INV-8");
        File.WriteAllText(Path.Combine(Inbox, "b.pdf"), "after");
        var taken = Make("c.pdf", "c", id: "INV-9");
        Directory.CreateDirectory(Path.Combine(Inbox, "Filed", "2026-03"));
        File.WriteAllText(Path.Combine(Inbox, "Filed", "2026-03", "2026-03-04 Contoso Ltd INV-9.pdf"), "already filed");
        var invalid = Make("d.pdf", "d", date: "04.03.2026");
        var ok = Make("e.pdf", "e", id: "INV-10");

        var plan = InvoiceFiling.Plan(Inbox, [pdf, scan, changed, taken, invalid, ok]);
        Assert.Contains("probably the same invoice twice", plan.Problems["a.pdf"]);
        Assert.Contains("a.pdf", plan.Problems["a-scan.png"]);
        Assert.Contains("changed after it was read", plan.Problems["b.pdf"]);
        Assert.Contains("already filed", plan.Problems["c.pdf"]);
        Assert.StartsWith("Date:", plan.Problems["d.pdf"]);
        Assert.False(plan.Problems.ContainsKey("e.pdf"));

        var results = new MoveJournal(Store).Apply(plan.Moves);
        Assert.Equal(["e.pdf"], results.Where(r => r.Moved).Select(r => r.File));
        Assert.Equal("already filed", File.ReadAllText(Path.Combine(Inbox, "Filed", "2026-03", "2026-03-04 Contoso Ltd INV-9.pdf")));
        Assert.True(File.Exists(Path.Combine(Inbox, "a.pdf")));
        Assert.True(File.Exists(Path.Combine(Inbox, "a-scan.png")));
    }

    [Fact]
    public void TamperedJournalTargetIsNeverFollowed()
    {
        var a = Make("x.pdf", "x");
        var journal = new MoveJournal(Store);
        Assert.True(Assert.Single(journal.Apply(InvoiceFiling.Plan(Inbox, [a]).Moves)).Moved);
        string entry = Directory.EnumerateFiles(Store, "*.json", SearchOption.AllDirectories).Single();
        string json = File.ReadAllText(entry);
        File.WriteAllText(entry, json.Replace("\"Target\":\"Filed\\\\2026-03\\\\2026-03-04 Contoso Ltd INV-7.pdf\"", "\"Target\":\"..\\\\..\\\\outside.pdf\"", StringComparison.Ordinal));
        Assert.NotEqual(json, File.ReadAllText(entry));
        var batch = Assert.IsType<RecoveryBatch>(journal.InspectLatest(Inbox));
        Assert.Equal(RecoveryState.NeedsReview, Assert.Single(batch.Entries).State);
        journal.UndoLatest(Inbox, batch.Id);
        Assert.True(File.Exists(Path.Combine(Inbox, "Filed", "2026-03", "2026-03-04 Contoso Ltd INV-7.pdf")));
        Assert.False(File.Exists(Path.Combine(sandbox, "outside.pdf")));
    }

    [Fact]
    public void HandoffKeepsNegativeTotalsNumericAndDropsStaleNotesOnceFiled()
    {
        var credit = Make("credit.pdf", "credit", supplier: "-2+3+cmd|' /C calc'!A0", id: "CN-1", total: "-45.00");
        var batch = InvoiceReconciliation.Scan(Inbox);
        var earlier = new[] { new MoveResult("credit.pdf", false, "Conflict in preview; skipped.") };
        var results = earlier.Concat(new MoveJournal(Store).Apply(InvoiceFiling.Plan(Inbox, [credit]).Moves)).ToArray();
        var writer = new StringWriter();
        InvoiceFiling.WriteHandoff(batch, [credit], results, new Dictionary<string, string>(), writer);
        string row = writer.ToString().Split("\r\n")[1];
        Assert.Contains(",\"-45.00\",", row);            // a plain negative number stays a number
        Assert.Contains("\"'-2+3+cmd", row);              // a formula that starts with '-' is still neutralised
        Assert.EndsWith(",\"\"", row);                    // filed: the earlier batch's conflict note is not repeated
        Assert.Contains("\"FILED\"", row);
    }

    [Fact]
    public void HandoffListsEveryFileWithStatusAndNeutralisesFormulas()
    {
        var filed = Make("a.pdf", "a", supplier: "=HYPERLINK(\"x\")");
        var heldBack = Make("b.pdf", "b", id: "INV-8");
        File.WriteAllText(Path.Combine(Inbox, "c.pdf"), "never confirmed");
        var batch = InvoiceReconciliation.Scan(Inbox);
        var plan = InvoiceFiling.Plan(Inbox, [filed, heldBack with { Sha256 = new string('0', 64) }]);
        var results = new MoveJournal(Store).Apply(plan.Moves);
        var writer = new StringWriter();
        InvoiceFiling.WriteHandoff(batch, [filed, heldBack], results, plan.Problems, writer);
        string[] lines = writer.ToString().Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(4, lines.Length);
        Assert.StartsWith("\"a.pdf\",\"FILED\",\"'=HYPERLINK", lines[1]);
        Assert.Contains("\"confirmed as read\"", lines[1]);
        Assert.StartsWith("\"b.pdf\",\"CONFIRMED_NOT_FILED\"", lines[2]);
        Assert.Contains("changed after it was read", lines[2]);
        Assert.StartsWith("\"c.pdf\",\"NOT_CONFIRMED\"", lines[3]);
    }
}
