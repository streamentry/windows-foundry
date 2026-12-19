using FileOrganizer.Core;
using Xunit;

namespace FileOrganizer.Tests;

public sealed class ReviewBudgetTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "fo-review-" + Guid.NewGuid().ToString("N"));
    private string StatePath => Path.Combine(folder, "review-budget.txt");
    private static DateOnly D(int month, int day) => new(2026, month, day);
    private static DateOnly D(int year, int month, int day) => new(year, month, day);

    public void Dispose() { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); }

    // The app's sequence: count the completion, and if allowed, reserve right before the Store call.
    private static bool Complete(ReviewBudget b, DateOnly day, string version) =>
        b.RecordCompletion(day, version) && b.TryReserve(day, version);

    [Fact]
    public void FreshInstallNeverAsksOnFirstCompletion()
    {
        var budget = new ReviewBudget(StatePath);
        Assert.False(Complete(budget, D(1, 5), "1.0.0"));
        Assert.Equal(new ReviewBudget.State(1, D(1, 5), 1, null, null), budget.Read());
    }

    [Fact]
    public void ThreeCompletionsOnOneDayAreNotEnough()
    {
        var budget = new ReviewBudget(StatePath);
        for (int i = 0; i < 5; i++) Assert.False(Complete(budget, D(1, 5), "1.0.0"));
        Assert.Equal(1, budget.Read()!.Days);
        Assert.Equal(5, budget.Read()!.Completions);
    }

    [Fact]
    public void ThreeCompletionsOnThreeDistinctDaysReserveExactlyOnce()
    {
        var budget = new ReviewBudget(StatePath);
        Assert.False(Complete(budget, D(1, 5), "1.0.0"));
        Assert.False(Complete(budget, D(1, 9), "1.0.0"));
        Assert.True(Complete(budget, D(1, 20), "1.0.0"));
        // Reserved before the Store call: the same event repeated, or later completions, never ask again in this version.
        Assert.Equal(new ReviewBudget.State(0, null, 0, D(1, 20), "1.0.0"), budget.Read());
        Assert.False(Complete(budget, D(1, 20), "1.0.0"));
        for (int day = 1; day <= 28; day++) Assert.False(Complete(budget, D(6, day), "1.0.0"));
    }

    [Fact]
    public void AnUpdateBefore120DaysDoesNotAsk()
    {
        var state = new ReviewBudget.State(2, D(4, 1), 9, D(1, 20), "1.0.0");
        Assert.False(ReviewBudget.Eligible(ReviewBudget.Count(state, D(5, 19)), D(5, 19), "1.1.0")); // 119 days, new version
        Assert.True(ReviewBudget.Eligible(ReviewBudget.Count(state, D(5, 20)), D(5, 20), "1.1.0"));
    }

    [Fact]
    public void AfterBothLimitsExpireANewQualifyingSessionIsNeeded()
    {
        // 120 days later and a new version, but the counters restarted at the attempt: three fresh days are needed.
        var budget = new ReviewBudget(StatePath);
        foreach (var day in new[] { D(1, 5), D(1, 9), D(1, 20) }) Complete(budget, day, "1.0.0");
        Assert.False(Complete(budget, D(5, 20), "1.1.0"));
        Assert.False(Complete(budget, D(5, 21), "1.1.0"));
        Assert.True(Complete(budget, D(5, 22), "1.1.0"));
    }

    [Fact]
    public void BeingBusyWhenTheAppCouldAskSpendsNothing()
    {
        var budget = new ReviewBudget(StatePath);
        budget.RecordCompletion(D(1, 5), "1.0.0");
        budget.RecordCompletion(D(1, 9), "1.0.0");
        Assert.True(budget.RecordCompletion(D(1, 20), "1.0.0"));
        // The user started another batch, so the app did not reserve. The next completion may still ask.
        Assert.True(Complete(budget, D(1, 21), "1.0.0"));
        Assert.False(budget.TryReserve(D(1, 21), "1.0.0"));
    }

    [Fact]
    public void SameVersionNeverAsksTwiceEvenAfterAYear()
    {
        var state = new ReviewBudget.State(5, D(3, 1), 30, D(2025, 1, 1), "1.0.0");
        Assert.False(ReviewBudget.Eligible(state, D(3, 2), "1.0.0"));
        Assert.True(ReviewBudget.Eligible(state, D(3, 2), "1.0.1"));
    }

    [Fact]
    public void AClockMovedBackwardsDoesNotCountNewDaysOrAllowAnAttempt()
    {
        var state = new ReviewBudget.State(2, D(6, 10), 2, null, null);
        var next = ReviewBudget.Count(state, D(6, 1));
        Assert.Equal(2, next.Days);
        Assert.False(ReviewBudget.Eligible(next, D(6, 1), "1.0.0"));
        var attempted = new ReviewBudget.State(5, D(6, 10), 5, D(6, 10), "1.0.0");
        Assert.False(ReviewBudget.Eligible(attempted, D(2026, 1, 1), "2.0.0"));
    }

    [Fact]
    public void ACorruptStateFileFailsClosed()
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(StatePath, "days=banana\n");
        var budget = new ReviewBudget(StatePath);
        Assert.Null(budget.Read());
        // Treated as an attempt made today in this version: nothing is reserved, and the rewritten file is valid again.
        Assert.False(Complete(budget, D(1, 5), "1.0.0"));
        var repaired = budget.Read();
        Assert.NotNull(repaired);
        Assert.Equal(D(1, 5), repaired!.LastAttempt);
        Assert.Equal(1, repaired.Completions);
    }

    [Fact]
    public void TheFileHoldsOnlyCountsDatesAndVersion()
    {
        var budget = new ReviewBudget(StatePath);
        Complete(budget, D(1, 5), "1.0.0");
        var keys = File.ReadAllLines(StatePath).Select(l => l[..l.IndexOf('=')]).ToArray();
        Assert.Equal(["version", "days", "lastDay", "completions", "lastAttempt", "lastAttemptVersion"], keys);
    }

    [Fact]
    public void ASecondWindowCannotReserveWhileTheFirstHoldsTheFile()
    {
        var budget = new ReviewBudget(StatePath);
        Complete(budget, D(1, 5), "1.0.0");
        using (new FileStream(StatePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Assert.Throws<IOException>(() => Complete(budget, D(1, 6), "1.0.0"));
        Assert.Equal(1, budget.Read()!.Completions);
    }
}
