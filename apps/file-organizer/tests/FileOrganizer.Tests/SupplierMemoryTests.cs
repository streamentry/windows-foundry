using FileOrganizer.Core;
using Xunit;
using Xunit.Abstractions;

namespace FileOrganizer.Tests;

public sealed class SupplierMemoryTests(ITestOutputHelper log)
{
    private static IReadOnlyList<TextRow> Rows(params string[] lines) => lines.Select((t, i) => new TextRow(1, i + 1, t)).ToArray();

    [Fact]
    public void SenderKeysReadEmailWebTaxAndIbanButNotTheBuyerBlock()
    {
        var keys = SenderKeys.From(Rows(
            "Northwind Traders Ltd", "billing@Northwind.example  ·  www.northwind.example", "VAT No: GB 123 4567 89",
            "Bill To:", "Customer Example Inc", "accounts@customer.example", "VAT GB999999999",
            "Invoice #: INV-1", "IBAN GB29 NWBK 6016 1331 9268 19"));
        Assert.Equal(["email:billing@northwind.example", "iban:GB29NWBK60161331926819", "tax:GB123456789", "web:northwind.example"], keys);
    }

    [Fact]
    public void BuyerLabelsNeedToStartTheRow()
    {
        // "Customer Example Inc" and an address at customer.example do not open a buyer block; "Customer:" does.
        Assert.Equal(["email:a@north.example"], SenderKeys.From(Rows("Customer Example Inc", "x", "y", "z", "a@north.example")));
        Assert.Empty(SenderKeys.From(Rows("Customer: Example Inc", "buyer@customer.example")));
        Assert.Equal(["tax:GB123456789"], SenderKeys.From(Rows("Ship to:", "a", "b", "c", "VAT GB123456789")));
    }

    [Fact]
    public void SuggestsOnlyWhenEveryKeyIsKnownAndAgrees()
    {
        var m = new SupplierMemory();
        Assert.True(m.Learn(["email:a@north.example", "tax:GB1"], "Northwind Traders Ltd"));
        Assert.Equal("Northwind Traders Ltd", m.Suggest(["email:a@north.example"])!.Supplier);
        Assert.Equal("Northwind Traders Ltd", m.Suggest(["email:a@north.example", "tax:GB1"])!.Supplier);
        Assert.Null(m.Suggest(["email:a@north.example", "web:other.example"])); // an unknown sender detail: new sender?
        Assert.Null(m.Suggest([]));
        m.Learn(["web:contoso.example"], "Contoso Supplies GmbH");
        Assert.Null(m.Suggest(["email:a@north.example", "web:contoso.example"])); // two suppliers: no guess
    }

    [Fact]
    public void AKeyConfirmedWithTwoSuppliersIsNeverUsedAgain()
    {
        var m = new SupplierMemory();
        m.Learn(["tax:GB999", "email:a@north.example"], "Northwind Traders Ltd");
        Assert.Equal("Northwind Traders Ltd", m.Suggest(["tax:GB999"])!.Supplier); // the known risk before the key is seen twice
        m.Learn(["tax:GB999", "email:b@contoso.example"], "Contoso Supplies GmbH");
        Assert.Null(m.Suggest(["tax:GB999"]));
        Assert.Equal("Contoso Supplies GmbH", m.Suggest(["tax:GB999", "email:b@contoso.example"])!.Supplier); // shared key ignored
        m.Learn(["tax:GB999"], "Northwind Traders Ltd");
        Assert.Null(m.Suggest(["tax:GB999"])); // stays shared
    }

    [Fact]
    public void SavesAndLoadsWithoutControlCharacters()
    {
        string dir = Directory.CreateTempSubdirectory("supplier-memory-").FullName;
        try
        {
            string path = Path.Combine(dir, "memory.tsv");
            var m = new SupplierMemory();
            m.Learn(["email:a@north.example"], "Northwind\tTraders\r\nLtd");
            m.Learn(["tax:GB999"], "A"); m.Learn(["tax:GB999"], "B");
            m.Save(path);
            var loaded = SupplierMemory.Load(path);
            Assert.Equal("Northwind Traders  Ltd", loaded.Suggest(["email:a@north.example"])!.Supplier);
            Assert.Null(loaded.Suggest(["tax:GB999"]));
            Assert.Equal(2, File.ReadAllLines(path).Length);
            Assert.False(File.Exists(path + ".tmp"));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void OcrPassesMustAgreeOnASenderKey()
    {
        var a = InvoiceTextExtractor.Extract("x.pdf", Rows("Northwind", "billing@northwind.example", "VAT GB123456789"), fromOcr: true);
        var b = InvoiceTextExtractor.Extract("x.pdf", Rows("Northwind", "bi1ling@northwind.example", "VAT GB123456789"), fromOcr: true);
        Assert.Equal(["tax:GB123456789"], InvoiceTextExtractor.Agree(a, b).SenderKeys);
        Assert.Equal(["tax:GB123456789"], InvoiceTextExtractor.Prefill(InvoiceTextExtractor.Agree(a, b)).SenderKeys);
    }

    /// <summary>
    /// Synthetic session: 240 invoices from 12 recurring suppliers whose names are letterhead only (never labeled, so the
    /// extractor never proposes them). Sender details vary: email, website, VAT, IBAN; two freelancers share a mail provider
    /// domain but not an address; one supplier prints no sender details; one changes its billing address half-way; half of
    /// the invoices also print the buyer's own VAT number outside the "Bill to" block. A simulated user confirms each invoice
    /// in order, typing the supplier whenever it is not pre-filled correctly.
    /// </summary>
    [Fact]
    public void SessionBenchmarkPrefillsRecurringSuppliersWithoutWrongSuggestions()
    {
        var suppliers = new (string Name, string[] Lines)[]
        {
            ("Northwind Traders Ltd", ["billing@northwind.example", "VAT No: GB 123 4567 89"]),
            ("Contoso Supplies GmbH", ["www.contoso-supplies.example", "USt-IdNr: DE 811 907 980"]),
            ("Fabrikam Office Co", ["accounts@fabrikam.example"]),
            ("Tailspin Print Shop", ["https://tailspin.example", "IBAN NL91 ABNA 0417 1643 00"]),
            ("Wide World Imports", ["invoices@wideworld.example", "Tax ID: 12-3456789"]),
            ("Litware Consulting", ["IBAN DE89 3704 0044 0532 0130 00"]),
            ("Adatum Cleaning Services", ["adatum.cleaning@mail.example"]),
            ("Proseware Hosting", ["www.proseware.example", "billing@proseware.example"]),
            ("Lucerne Design", ["lucerne.design@mail.example"]), // same provider domain as Adatum, different address
            ("Alpine Ski House", ["ABN 51 824 753 556"]),
            ("Coho Winery", []),                                  // no sender details at all
            ("Margie's Travel", ["bookings@margies.example"]),   // changes address half-way
        };
        var rng = new Random(20261218);
        var memory = new SupplierMemory();
        int correct = 0, wrong = 0, empty = 0, typedChars = 0, allChars = 0, total = 240;
        for (int i = 0; i < total; i++)
        {
            int s = rng.Next(suppliers.Length);
            var (name, sender) = suppliers[s];
            if (s == 11 && i >= total / 2) sender = ["billing@margiestravel.example"];
            var lines = new List<string> { name };
            lines.AddRange(sender);
            lines.AddRange(["INVOICE", $"Invoice #: INV-{rng.Next(1000, 99999)}", "Date: 2026-11-" + rng.Next(10, 29), "Bill To:", "Customer Example Inc", "accounts@customer.example"]);
            if (rng.Next(2) == 0) lines.Add("Reverse charge applies. VAT GB 999 9999 99");
            lines.Add($"Total Due: {rng.Next(10, 900)}.00 EUR");
            var review = InvoiceTextExtractor.Extract($"inv-{i:000}.pdf", Rows([.. lines]));
            Assert.Null(review.ValueOf("Supplier"));
            var suggestion = memory.Suggest(review.SenderKeys);
            allChars += name.Length;
            if (suggestion is null) { empty++; typedChars += name.Length; }
            else if (suggestion.Supplier == name) correct++;
            else { wrong++; typedChars += name.Length; log.WriteLine($"inv-{i:000}: suggested {suggestion.Supplier} for {name} via {string.Join(", ", suggestion.Keys)}"); }
            memory.Learn(review.SenderKeys, name);
        }
        log.WriteLine($"{total} invoices: supplier pre-filled correctly {correct}, wrong {wrong}, not pre-filled {empty}; " +
            $"supplier characters typed {typedChars} of {allChars} ({1 - (double)typedChars / allChars:P0} fewer).");
        Assert.True(wrong <= 1, $"{wrong} wrong supplier suggestions");
        Assert.True(correct >= total * 0.8, $"only {correct} correct pre-fills");
    }
}
