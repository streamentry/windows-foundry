using FileOrganizer.Core;
using Xunit;

namespace FileOrganizer.Tests;

public sealed class ReviewTextTests
{
    private static IReadOnlyList<TextRow> Rows(params string[] lines) => lines.Select((t, i) => new TextRow(1, i + 1, t)).ToArray();

    [Fact]
    public void EveryTemplateParsesBackToItsOwnKeyAndArguments()
    {
        foreach (var (key, template) in ReviewText.English)
        {
            int count = System.Text.RegularExpressions.Regex.Matches(template, @"\{\d+\}").Select(m => m.Value).Distinct().Count();
            // Values that contain separators the templates use (quotes, commas, parentheses, a slash without spaces). A field-first
            // template's first argument is always a field name, which never contains ": ".
            string[] args = Enumerable.Range(0, count)
                .Select(i => i == 0 && ReviewText.FieldFirst.Contains(key) ? "Invoice ID" : $"v{i} '1,234.5' (x) 03/04; z").ToArray();
            string message = ReviewText.Format(key, args);
            Assert.True(ReviewText.TryParse(message, out string found, out string[] parsed), message);
            Assert.Equal(key, found);
            Assert.True(args.SequenceEqual(parsed), key + ": " + string.Join(" | ", parsed));
        }
    }

    [Fact]
    public void SpecificTotalMessagesWinOverTheGenericOne()
    {
        string nested = ReviewText.Format("TotalNumber", ReviewText.Format("NumberUnclear", "1.2.3"));
        Assert.True(ReviewText.TryParse(nested, out string key, out string[] args));
        Assert.Equal("TotalNumber", key);
        Assert.True(ReviewText.TryParse(args[0], out string inner, out _));
        Assert.Equal("NumberUnclear", inner);

        Assert.True(ReviewText.TryParse(ReviewText.Format("TotalNegative"), out key, out _));
        Assert.Equal("TotalNegative", key);
    }

    [Fact]
    public void TheWindowsEnglishResourcesMatchTheTemplates()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "src", "FileOrganizer.App", "Strings", "en-US", "Resources.resw"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var resources = System.Xml.Linq.XDocument.Load(Path.Combine(dir!.FullName, "src", "FileOrganizer.App", "Strings", "en-US", "Resources.resw"))
            .Root!.Elements("data").ToDictionary(d => (string)d.Attribute("name")!, d => (string?)d.Element("value") ?? "");
        foreach (var (key, template) in ReviewText.English)
        {
            Assert.True(resources.TryGetValue("Review" + key, out string? value), "missing resource Review" + key);
            Assert.Equal(template, value);
        }
    }

    [Fact]
    public void UnknownTextIsNotClaimed() =>
        Assert.False(ReviewText.TryParse("Access to the path is denied.", out _, out _));

    [Fact]
    public void MessagesTheCoreProducesAreAllInTheCatalog()
    {
        var reviews = new[]
        {
            InvoiceTextExtractor.Extract("a.pdf", Rows("Invoice INV-77x", "Date: 03/04/2026", "Total: 1,234 $", "Total: 99.00 EUR"), fromOcr: true),
            InvoiceTextExtractor.Extract("b.pdf", Rows("Credit note", "Total: -45.00 EUR", "Date: 31/02/2026"), fromOcr: true),
            InvoiceTextExtractor.Extract("c.pdf", Rows("Invoice No: A-1", "Date: 01/02/26", "Total: 1.234.56", "Subtotal 10.00", "Tax 1.00", "Total due 12.00 USD")),
            InvoiceTextExtractor.Prefill(InvoiceTextExtractor.Agree(
                InvoiceTextExtractor.Extract("d.pdf", Rows("Vendor: Contoso", "Invoice No: C-1", "Date: 2026-03-04", "Total: 10.00 EUR"), fromOcr: true),
                InvoiceTextExtractor.Extract("d.pdf", Rows("Vendor: Contoso", "Invoice No: C-7", "Date: 2026-03-04"), fromOcr: true))),
            InvoiceIntake.Parse("e.txt", "Supplier: X\nDate: 4/3/2026\nCurrency: eur\nTotal: -1\nInvoice ID: 1\nInvoice ID: 2"),
        };
        var messages = reviews.SelectMany(r => r.Problems)
            .Concat(InvoiceFiling.Validate("", "", "2026-13-01", "eu", "1,0")).ToList();
        Assert.True(messages.Count >= 15, string.Join("\n", messages));
        Assert.All(messages, m => Assert.True(ReviewText.TryParse(m, out _, out _), m));
    }
}
