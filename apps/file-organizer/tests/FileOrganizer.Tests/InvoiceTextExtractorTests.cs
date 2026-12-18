using FileOrganizer.Core;
using Xunit;
using Xunit.Abstractions;

namespace FileOrganizer.Tests;

public class InvoiceTextExtractorTests(ITestOutputHelper output)
{
    private static InvoiceReview X(params string[] lines) =>
        InvoiceTextExtractor.Extract("doc.pdf", lines.Select((l, i) => new TextRow(1, i + 1, l)).ToArray());

    /// <summary>V2 gate (text level): >=99% precision among auto-proposed fields and every ambiguous document routed to review.</summary>
    [Fact]
    public void SyntheticCorpusOf300MeetsPrecisionGate()
    {
        var docs = InvoiceCorpus.Generate(300);
        var reviews = docs.Select(d => InvoiceTextExtractor.Extract(d.Name, InvoiceCorpus.Rows(d))).ToArray();
        var s = InvoiceCorpus.Evaluate(docs, reviews);
        output.WriteLine($"documents={s.Documents} proposed={s.Proposed} correct={s.Correct} precision={s.Precision:P2} falseProposals={s.FalseProposals} missed={s.Missed} unroutedAmbiguous={s.UnroutedAmbiguous}");
        foreach (var e in s.Errors.Take(25)) output.WriteLine("  " + e);
        Assert.True(s.Precision >= 0.99, $"precision {s.Precision:P2}");
        Assert.Equal(0, s.FalseProposals);
        Assert.Equal(0, s.UnroutedAmbiguous);
        Assert.Equal(0, s.Missed);
    }

    [Theory]
    [InlineData("1,234.56", "1234.56")]
    [InlineData("1.234,56", "1234.56")]
    [InlineData("1,234,567.8", "1234567.80")]
    [InlineData("99,5", "99.50")]
    [InlineData("1200", "1200.00")]
    public void NormalizesUnambiguousNumbers(string raw, string expected)
    {
        Assert.Equal(expected, InvoiceTextExtractor.NormalizeNumber(raw, out var problem));
        Assert.Null(problem);
    }

    [Theory]
    [InlineData("1,234")]
    [InlineData("1.234")]
    [InlineData("1,23,4.5")]
    [InlineData("1.234.56")]
    public void RefusesAmbiguousNumbers(string raw)
    {
        Assert.Null(InvoiceTextExtractor.NormalizeNumber(raw, out var problem));
        Assert.NotNull(problem);
    }

    [Fact]
    public void IgnoresDueDatesSubtotalsAndVatLines()
    {
        var r = X("Invoice No: INV-7", "Due Date: 2026-02-01", "Invoice Date: 2026-01-02", "Subtotal: 100.00 EUR", "Total VAT: 20.00 EUR", "Total: 120.00 EUR");
        Assert.Equal("2026-01-02", r.ValueOf("Date"));
        Assert.Equal("120.00", r.ValueOf("Total"));
        Assert.Equal("EUR", r.ValueOf("Currency"));
        Assert.Equal("INV-7", r.ValueOf("Invoice ID"));
    }

    [Fact]
    public void AmbiguousDateIsResolvedOnlyWithAnExplicitConvention()
    {
        var rows = new[] { new TextRow(1, 1, "Date: 03/04/2026") };
        Assert.Null(InvoiceTextExtractor.Extract("d", rows).ValueOf("Date"));
        Assert.Equal("2026-04-03", InvoiceTextExtractor.Extract("d", rows, DateConvention.DayFirst).ValueOf("Date"));
        Assert.Equal("2026-03-04", InvoiceTextExtractor.Extract("d", rows, DateConvention.MonthFirst).ValueOf("Date"));
    }

    [Fact]
    public void EvidenceKeepsPageRowAndSourceText()
    {
        var r = InvoiceTextExtractor.Extract("d", [new TextRow(2, 14, "Grand Total € 1.190,00")]);
        var e = Assert.Single(r.Evidence, x => x.Field == "Total");
        Assert.Equal((2, 14, "1190.00", "Grand Total € 1.190,00"), (e.Page, e.Line, e.Value, e.Source));
    }

    // Regressions from real Windows OCR output (Windows 11 26200, Windows.Media.Ocr en-US).
    [Fact]
    public void OcrSplitAmountIsRoutedToReviewNotReadAsFirstDigits()
    {
        var r = X("Total Due: $1 ,040.83 USD");
        Assert.Null(r.ValueOf("Total"));
        Assert.Contains(r.Problems, p => p.Contains("split by OCR", StringComparison.Ordinal));
    }

    [Fact]
    public void CreditNoteMinusSignIsNotStrippedAsLabelPunctuation()
    {
        var r = X("Total: -4,032.37 EUR");
        Assert.Null(r.ValueOf("Total"));
        Assert.Contains(r.Problems, p => p.Contains("negative", StringComparison.Ordinal));
    }

    [Fact]
    public void OcrCurrencySymbolIsNotTrustedButIsoCodeIs()
    {
        var rows = new[] { new TextRow(1, 1, "Total €941.11") };
        Assert.Equal("EUR", InvoiceTextExtractor.Extract("d", rows).ValueOf("Currency"));
        Assert.Null(InvoiceTextExtractor.Extract("d", rows, fromOcr: true).ValueOf("Currency"));
        Assert.Equal("941.11", InvoiceTextExtractor.Extract("d", rows, fromOcr: true).ValueOf("Total"));
        Assert.Equal("EUR", InvoiceTextExtractor.Extract("d", [new TextRow(1, 1, "Total 941.11 EUR")], fromOcr: true).ValueOf("Currency"));
    }

    /// <summary>From the CI runner's OCR build: "A81-3813" → "ABI-3813" and "Litware Consulting" → "Li tware Consul ting" in both passes.</summary>
    [Fact]
    public void OcrIdsAndSupplierNamesAreCandidatesNeverProposals()
    {
        TextRow[] rows = [new(1, 1, "Supplier: Li tware Consul ting"), new(1, 2, "Invoice No: ABI-3813"), new(1, 3, "Date: 2026-03-14"), new(1, 4, "Total: 120.50 EUR")];
        var ocr = InvoiceTextExtractor.Agree(InvoiceTextExtractor.Extract("s", rows, fromOcr: true), InvoiceTextExtractor.Extract("s", rows, fromOcr: true));
        Assert.Null(ocr.ValueOf("Supplier"));
        Assert.Null(ocr.ValueOf("Invoice ID"));
        Assert.Equal("ABI-3813", ocr.CandidateOf("Invoice ID"));
        Assert.Equal("120.50", ocr.ValueOf("Total"));
        Assert.Equal("2026-03-14", ocr.ValueOf("Date"));
        var text = InvoiceTextExtractor.Extract("s", rows);
        Assert.Equal("ABI-3813", text.ValueOf("Invoice ID"));
    }

    [Fact]
    public void PrefillNeverAcceptsOcrValuesButKeepsThemAsSingleCandidates()
    {
        TextRow[] rows = [new(1, 1, "Invoice No: A-77"), new(1, 2, "Date: 2026-03-14"), new(1, 3, "Total: 50.00 EUR"), new(1, 4, "Total: 50.00 EUR")];
        var agreed = InvoiceTextExtractor.Agree(InvoiceTextExtractor.Extract("p", rows, fromOcr: true), InvoiceTextExtractor.Extract("p", rows, fromOcr: true));
        Assert.Equal("50.00", agreed.ValueOf("Total"));
        var shown = InvoiceTextExtractor.Prefill(agreed);
        foreach (string f in InvoiceCorpus.Fields) Assert.Null(shown.ValueOf(f));
        Assert.Equal("50.00", shown.CandidateOf("Total"));
        Assert.Equal("2026-03-14", shown.CandidateOf("Date"));
        Assert.Contains(shown.Problems, p => p == "Total: '50.00' pre-filled from OCR (both passes agree); confirm.");
        Assert.Equal(agreed.Evidence.Count, shown.Evidence.Count);
    }

    [Fact]
    public void OcrDroppedHashStillFindsInvoiceNumberButNotTitles()
    {
        Assert.Equal("INV-80554", X("Invoice INV-80554").ValueOf("Invoice ID"));
        Assert.Null(X("Tax invoice", "INVOICE").Evidence.FirstOrDefault(e => e.Field.StartsWith("Invoice ID", StringComparison.Ordinal)));
    }

    [Fact]
    public void ThreeDigitGroupIsThousandsOnlyForKnownTwoOrZeroDecimalCurrency()
    {
        Assert.Equal("2264.00", X("Currency: USD", "Total: 2,264").ValueOf("Total"));
        Assert.Null(X("Currency: KWD", "Total: 2,264").ValueOf("Total"));
        Assert.Null(X("Total: 2,264").ValueOf("Total"));
        Assert.Equal("75751.00", X("Total ¥75,751").ValueOf("Total"));
    }

    [Fact]
    public void VendorIdIsNotASupplierName()
        => Assert.Null(X("Vendor ID: 12345", "Supplier: Example Co").Evidence.FirstOrDefault(e => e.Field == "Supplier" && e.Value.StartsWith("ID")));

    [Fact]
    public void ConflictingValuesStayAsCandidatesNotProposals()
    {
        var r = X("Invoice No: A1", "Invoice No: A2");
        Assert.Null(r.ValueOf("Invoice ID"));
        Assert.Equal(2, r.Evidence.Count(e => e.Field == "Invoice ID (candidate)"));
        Assert.Contains(r.Problems, p => p.StartsWith("Invoice ID: 2 different values", StringComparison.Ordinal));
    }
}
