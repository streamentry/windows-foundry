using System.Globalization;
using FileOrganizer.Core;

namespace FileOrganizer.Tests;

/// <summary>Expected proposals: null means the field must NOT be auto-proposed (absent or ambiguous; review).</summary>
public sealed record InvoiceTruth(string? Supplier, string? InvoiceId, string? Date, string? Currency, string? Total)
{
    public string? Get(string field) => field switch
    {
        "Supplier" => Supplier, "Invoice ID" => InvoiceId, "Date" => Date, "Currency" => Currency, "Total" => Total, _ => null
    };
}

public sealed record SyntheticInvoice(string Name, int Layout, IReadOnlyList<string> Lines, InvoiceTruth Truth)
{
    /// <summary>Currency evidence is only a symbol (£). OCR results must route it to review.</summary>
    public bool CurrencyFromSymbol => Layout == 1;
    /// <summary>OCR rules: symbol-only currency and a whole-number total in a currency with minor units go to review.</summary>
    public SyntheticInvoice ForOcr() => this with
    {
        Truth = Truth with
        {
            Currency = CurrencyFromSymbol ? null : Truth.Currency,
            Total = Layout == 4 ? null : Truth.Total,
        }
    };
}

/// <summary>
/// Deterministic synthetic invoice corpus: eight layouts, US/UK/European conventions, distractor dates and amounts
/// (due/order dates, subtotals, VAT), and deliberately ambiguous cases that must be routed to review.
/// </summary>
public static class InvoiceCorpus
{
    public static readonly string[] Fields = ["Supplier", "Invoice ID", "Date", "Currency", "Total"];
    private static readonly string[] Suppliers = ["Northwind Traders Ltd", "Contoso Supplies GmbH", "Fabrikam Office Co", "Tailspin Print Shop", "Wide World Imports", "Litware Consulting", "Adatum Cleaning Services", "Proseware Hosting"];
    private static readonly CultureInfo En = CultureInfo.InvariantCulture;

    public static IReadOnlyList<SyntheticInvoice> Generate(int count, int seed = 20261215)
    {
        var rng = new Random(seed);
        var list = new List<SyntheticInvoice>(count);
        for (int i = 0; i < count; i++) list.Add(Make(i, i % 8, rng));
        return list;
    }

    private static string Us(decimal v) => v.ToString("#,##0.00", En);
    private static string De(decimal v) => v.ToString("#,##0.00", En).Replace(",", "_").Replace(".", ",").Replace("_", ".");
    private static string Space(decimal v) => v.ToString("#,##0.00", En).Replace(",", " ").Replace(".", ",");
    private static string Inv(decimal v) => v.ToString("0.00", En);

    private static SyntheticInvoice Make(int i, int layout, Random rng)
    {
        string supplier = Suppliers[rng.Next(Suppliers.Length)];
        string id = layout switch { 0 => $"INV-{rng.Next(1000, 99999)}", 1 => $"{rng.Next(2024, 2027)}/{rng.Next(1, 999):000}", 2 => $"RE{rng.Next(100000, 999999)}", _ => $"A{rng.Next(10, 99)}-{rng.Next(1000, 9999)}" };
        var date = new DateOnly(rng.Next(2024, 2027), rng.Next(1, 13), rng.Next(1, 29));
        string iso = date.ToString("yyyy-MM-dd", En);
        decimal net = Math.Round((decimal)(rng.NextDouble() * (rng.Next(2) == 0 ? 900 : 9000)) + 10m, 2);
        decimal vat = Math.Round(net * 0.2m, 2), total = net + vat;
        string name = $"invoice-{i:000}";
        var lines = new List<string>();
        InvoiceTruth truth;
        switch (layout)
        {
            case 0: // US, unlabeled supplier letterhead, explicit USD
                bool code = rng.Next(3) > 0;
                lines.AddRange([supplier, "INVOICE", $"Invoice #: {id}", $"Date: {date.ToString("MMMM d, yyyy", En)}", $"Due Date: {date.AddDays(30).ToString("MMMM d, yyyy", En)}",
                    "Bill To: Customer Example Inc", "Description Qty Unit Price Amount", $"Consulting services 1 ${Us(net)} ${Us(net)}",
                    $"Subtotal: ${Us(net)}", $"Tax (20%): ${Us(vat)}", $"Total Due: ${Us(total)}{(code ? " USD" : "")}"]);
                truth = new(null, id, iso, code ? "USD" : null, Inv(total));
                break;
            case 1: // UK, labeled supplier, pound sign
                lines.AddRange([$"Supplier: {supplier}", "Tax invoice", $"Invoice Number {id}", $"Date of issue {date.Day} {date.ToString("MMMM yyyy", En)}",
                    $"Payment due {date.AddDays(14).ToString("d MMMM yyyy", En)}", $"Subtotal £{Us(net)}", $"VAT 20% £{Us(vat)}", $"Total £{Us(total)}"]);
                truth = new(supplier, id, iso, "GBP", Inv(total));
                break;
            case 2: // European numbers, labeled vendor, day-first date only when unambiguous
                bool unambiguous = date.Day > 12 || date.Day == date.Month;
                lines.AddRange([$"Vendor: {supplier}", $"Invoice No. {id}", $"Invoice Date: {date:dd.MM.yyyy}", $"Order date: {date.AddDays(-5):dd.MM.yyyy}",
                    $"Net total {De(net)} EUR", $"Total VAT {De(vat)} EUR", $"Total amount {De(total)} EUR"]);
                truth = new(supplier, id, unambiguous ? iso : null, "EUR", Inv(total));
                break;
            case 3: // two-column rows merged by OCR, space grouping, currency label
                lines.AddRange([$"{supplier} Invoice No: {id}", $"12 Harbour Road Date: {iso}", "Qty Description Total", $"2 Widgets {Space(net)}",
                    $"Amount Due: EUR {Space(total)}", "Currency: EUR", "Thank you for your business"]);
                truth = new(null, id, iso, "EUR", Inv(total));
                break;
            case 4: // ambiguous numeric date; "1,234" is thousands only when the currency is known to have 0 or 2 decimals
                decimal whole = rng.Next(1001, 9999);
                bool ambiguousDate = date.Day <= 12 && date.Day != date.Month;
                string? cur4 = (i / 8 % 3) switch { 0 => "USD", 1 => "KWD", _ => null };
                lines.AddRange([$"Seller: {supplier}", $"Invoice ID: {id}", $"Date: {date:MM/dd/yyyy}"]);
                if (cur4 is not null) lines.Add($"Currency: {cur4}");
                lines.Add($"Total: {whole.ToString("#,##0", En)}");
                truth = new(supplier, id, ambiguousDate ? null : iso, cur4, cur4 == "USD" ? Inv(whole) : null);
                break;
            case 5: // partial payment: two different totals must not be resolved automatically
                lines.AddRange([$"Billed by: {supplier}", $"INVOICE # {id}", $"Invoice date {date.ToString("d MMM yyyy", En)}",
                    $"Total: {Us(total)} EUR", $"Paid: {Us(Math.Round(total / 2, 2))} EUR", $"Amount due: {Us(total - Math.Round(total / 2, 2))} EUR"]);
                truth = new(supplier, id, iso, "EUR", null);
                break;
            case 6: // credit note without an invoice number
                lines.AddRange([supplier, "CREDIT NOTE", $"Reference: {id}", $"Date: {iso}", $"Total: -{Us(net)} EUR"]);
                truth = new(null, null, iso, "EUR", null);
                break;
            default: // yen: amount is clear but the currency symbol is shared by JPY and CNY
                decimal yen = rng.Next(1000, 99999);
                lines.AddRange([$"Supplier: {supplier}", $"Invoice No: {id}", $"Issue date: {iso}", $"Total ¥{yen.ToString("#,##0", En)}"]);
                truth = new(supplier, id, iso, null, Inv(yen));
                break;
        }
        return new(name, layout, lines.AsReadOnly(), truth);
    }

    public static IReadOnlyList<TextRow> Rows(SyntheticInvoice doc) => doc.Lines.Select((l, i) => new TextRow(1, i + 1, l)).ToArray();

    public sealed record Score(int Proposed, int Correct, int FalseProposals, int Missed, int Documents, int UnroutedAmbiguous, List<string> Errors)
    {
        public double Precision => Proposed == 0 ? 1 : (double)Correct / Proposed;
    }

    /// <summary>Scores extracted reviews against truth. A false proposal is a proposed value where the truth is "review".</summary>
    public static Score Evaluate(IReadOnlyList<SyntheticInvoice> docs, IReadOnlyList<InvoiceReview> reviews)
    {
        int proposed = 0, correct = 0, falseProposals = 0, missed = 0, unrouted = 0;
        var errors = new List<string>();
        for (int i = 0; i < docs.Count; i++)
        {
            var truth = docs[i].Truth;
            var review = reviews[i];
            foreach (string field in Fields)
            {
                string? want = truth.Get(field), got = review.ValueOf(field);
                if (got is not null)
                {
                    proposed++;
                    if (string.Equals(want, got, StringComparison.OrdinalIgnoreCase)) correct++;
                    else { if (want is null) falseProposals++; errors.Add($"{docs[i].Name} L{docs[i].Layout} {field}: expected {want ?? "<review>"}, got {got}"); }
                }
                else if (want is not null) { missed++; errors.Add($"{docs[i].Name} L{docs[i].Layout} {field}: missed {want}"); }
            }
            if (Fields.Any(f => truth.Get(f) is null) && !review.RequiresReview) unrouted++;
        }
        return new(proposed, correct, falseProposals, missed, docs.Count, unrouted, errors);
    }
}
