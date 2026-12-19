using Foundry.Telemetry;
using Xunit;

namespace Foundry.Telemetry.Tests;

/// <summary>The on-disk records under the app's local data folder.</summary>
public sealed class StorageTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "foundry-telemetry-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    }

    [Fact]
    public void RecordsRoundTripAndDelete()
    {
        var storage = new FileTelemetryStorage(folder);
        Assert.Null(storage.Read("queue"));
        storage.Write("queue", "[1]");
        storage.Write("queue", "[2]");
        Assert.Equal("[2]", storage.Read("queue"));
        Assert.Equal(new[] { "queue.json" }, Directory.GetFiles(folder).Select(Path.GetFileName));
        storage.Delete("queue");
        storage.Delete("queue"); // deleting twice is fine
        Assert.Empty(Directory.GetFiles(folder));
    }

    [Theory]
    [InlineData("")]
    [InlineData("../queue")]
    [InlineData("Queue")]
    [InlineData("queue.json")]
    [InlineData("abcdefghijklmnopqrstuvwxyzabcdefg")]
    public void RecordNamesCannotLeaveTheFolder(string name)
    {
        var storage = new FileTelemetryStorage(folder);
        Assert.Throws<ArgumentException>(() => storage.Write(name, "x"));
    }

    // Opting out must leave no identifier or queued event on disk, only the choice itself.
    [Fact]
    public void OptOutLeavesOnlyTheChoiceOnDisk()
    {
        var storage = new FileTelemetryStorage(folder);
        var client = new TelemetryClient(TestKeys.Options(), storage, new ScriptedTransport(), new ManualTime(TestKeys.Start), new CountingRandom());
        client.Foreground();
        Assert.NotNull(storage.Read("install"));
        Assert.NotNull(storage.Read("queue"));
        client.SetEnabled(false);
        Assert.Equal(new[] { "consent.json" }, Directory.GetFiles(folder).Select(Path.GetFileName));
        client.Dispose();
    }
}
