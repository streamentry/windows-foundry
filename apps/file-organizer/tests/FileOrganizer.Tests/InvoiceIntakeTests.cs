using FileOrganizer.Core;
using Xunit;

namespace FileOrganizer.Tests;

public class InvoiceIntakeTests
{
    private const string Valid = "Supplier: Example Co\nInvoice ID: INV-1\nDate: 2026-12-12\nCurrency: USD\nTotal: 123.45";
    [Fact]
    public void PreservesEvidenceAndDoesNotGuess()
    {
        var r = InvoiceIntake.Parse("a.txt", Valid);
        Assert.False(r.RequiresReview);
        Assert.Equal("123.45", r.ValueOf("Total"));
        Assert.Equal(5, r.Evidence.Single(x => x.Field == "Total").Line);
        Assert.True(InvoiceIntake.Parse("b.txt", "123.45").RequiresReview);
    }
    [Fact]
    public void RejectsAmbiguityAndConflictingValues()
    {
        var r = InvoiceIntake.Parse("a.txt", Valid.Replace("2026-12-12", "12/11/26") + "\nTotal: 999");
        Assert.True(r.RequiresReview);
        Assert.Null(r.ValueOf("Total"));
    }
    [Fact]
    public void RepeatedInvoiceIdentityIsNotAssumedToBeAnExactDuplicate()
    {
        var r = InvoiceIntake.FlagConflicts([InvoiceIntake.Parse("a.txt", Valid), InvoiceIntake.Parse("b.txt", Valid.Replace("123.45", "999.00"))]);
        Assert.All(r, x => Assert.True(x.RequiresReview));
    }
}
