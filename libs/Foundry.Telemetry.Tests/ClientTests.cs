using System.Text.Json;
using Foundry.Telemetry;
using Xunit;

namespace Foundry.Telemetry.Tests;

public class ConsentTests
{
    // Owner decision 2026-12-19: on by default in configured builds, with no prompt.
    [Fact]
    public void ConfiguredBuildIsOnFromFirstLaunch()
    {
        var h = new Harness();
        Assert.True(h.Client.Available);
        Assert.True(h.Client.Enabled);
        h.Client.Foreground();
        Assert.Equal(new[] { "first_open", "session_start" }, h.QueuedNames());
        Assert.NotNull(h.Storage.Read("install"));
        Assert.Null(h.Storage.Read("consent"));
    }

    [Fact]
    public void FirstOpenIsSentOncePerInstall()
    {
        var h = new Harness();
        h.Client.Foreground();
        h.Client.Background();
        h.Restart().Foreground();
        Assert.Single(h.QueuedNames(), n => n == "first_open");
    }

    // A build without endpoint and key must neither send nor store anything (no files under LocalAppData).
    [Fact]
    public async Task UnconfiguredClientStoresAndSendsNothing()
    {
        var storage = new MemoryTelemetryStorage();
        var transport = new ScriptedTransport();
        var client = new TelemetryClient(null, storage, transport, new ManualTime(TestKeys.Start), new CountingRandom());
        client.Foreground();
        client.SetEnabled(true);
        Assert.False(client.Track("feature_used"));
        client.Background();
        await client.FlushAsync();
        Assert.False(client.Enabled);
        Assert.False(client.Available);
        Assert.Equal(0, storage.Writes);
        Assert.Empty(storage.Names);
        Assert.Empty(transport.Requests);
    }

    [Fact]
    public async Task OptOutWipesQueueAndInstallIdAndSurvivesRestart()
    {
        var h = new Harness();
        h.Client.Foreground();
        var oldInstall = h.Client.InstallIdForPrivacy;
        h.Client.SetEnabled(false);

        Assert.False(h.Client.Enabled);
        Assert.Equal(0, h.Client.PendingCount);
        Assert.Null(h.Storage.Read("queue"));
        Assert.Null(h.Storage.Read("install"));
        Assert.Equal("off", h.Storage.Read("consent"));
        Assert.Null(h.Client.InstallIdForPrivacy);

        await h.Client.FlushAsync();
        h.Time.Advance(TimeSpan.FromMinutes(5));
        Assert.Empty(h.Transport.Requests);

        var reopened = h.Restart();
        reopened.Foreground();
        Assert.False(reopened.Enabled);
        Assert.Equal(0, reopened.PendingCount);
        Assert.Null(h.Storage.Read("install"));

        reopened.SetEnabled(true);
        Assert.True(reopened.Enabled);
        Assert.NotEqual(oldInstall, reopened.InstallIdForPrivacy); // a new, unlinked install id
        Assert.Equal(new[] { "first_open", "session_start" }, h.QueuedNames());
    }

    [Fact]
    public async Task OptOutCancelsAnInFlightSendAndIgnoresItsResult()
    {
        var h = new Harness();
        var cancelled = false;
        var gate = new TaskCompletionSource<TelemetryResponse>();
        h.Transport.Hang = async token =>
        {
            using var _ = token.Register(() => { cancelled = true; gate.TrySetCanceled(token); });
            return await gate.Task;
        };
        h.Client.Foreground();
        var flight = h.Client.FlushAsync();
        Assert.Single(h.Transport.Requests);

        h.Client.SetEnabled(false);
        await flight;

        Assert.True(cancelled);
        Assert.Equal(0, h.Client.PendingCount);
        Assert.Null(h.Storage.Read("queue"));
    }
}

public class DeliveryTests
{
    [Fact]
    public async Task SendsAnEncryptedBatchWithAppMetadataAndNoPersonalFields()
    {
        var h = new Harness();
        h.Client.Foreground();
        await h.Client.FlushAsync();

        var (endpoint, _) = Assert.Single(h.Transport.Requests);
        Assert.Equal("https://telemetry.example.test/v1/ingest", endpoint.ToString());
        var batch = h.Transport.Batch(0);
        Assert.Equal(TestKeys.App, batch.GetProperty("app").GetString());
        Assert.Equal("production", batch.GetProperty("environment").GetString());
        Assert.Equal("windows", batch.GetProperty("platform").GetString());
        Assert.Equal("1.2.3", batch.GetProperty("version").GetString());
        Assert.Equal("direct", batch.GetProperty("distribution").GetString());
        var names = batch.EnumerateObject().Select(p => p.Name).ToHashSet();
        Assert.Subset(new HashSet<string> { "app", "environment", "platform", "version", "os", "device", "locale", "arch", "distribution", "sdk_version", "events" }, names);
        foreach (var e in batch.GetProperty("events").EnumerateArray())
        {
            Assert.Equal(new[] { "id", "install_id", "session_id", "name", "occurred_at", "props" }, e.EnumerateObject().Select(p => p.Name));
            Assert.Equal(TestKeys.Start.ToUnixTimeMilliseconds(), e.GetProperty("occurred_at").GetInt64());
        }
        Assert.Equal(0, h.Client.PendingCount);
    }

    [Fact]
    public async Task SessionEndCarriesDurationOnly()
    {
        var h = new Harness();
        h.Client.Foreground();
        h.Time.Advance(TimeSpan.FromSeconds(90.4)); // timers send first_open and session_start
        h.Client.Background();
        await h.Client.FlushAsync();
        var last = h.Transport.Batch(h.Transport.Requests.Count - 1).GetProperty("events").EnumerateArray().Last();
        Assert.Equal("session_end", last.GetProperty("name").GetString());
        Assert.Equal(90, last.GetProperty("props").GetProperty("duration_seconds").GetInt64());
        Assert.Single(last.GetProperty("props").EnumerateObject());
    }

    [Fact]
    public async Task EventIdsStayTheSameAcrossRetries()
    {
        var h = new Harness();
        h.Transport.Script.Enqueue(new TelemetryResponse(503));
        h.Transport.Script.Enqueue(new TelemetryResponse(0));
        h.Client.Foreground();
        await h.Client.FlushAsync();
        h.Time.Advance(TimeSpan.FromMinutes(10)); // backoff timers retry
        Assert.True(h.Transport.Requests.Count >= 3);
        Assert.Equal(h.Transport.EventIds(0), h.Transport.EventIds(1));
        Assert.Equal(h.Transport.EventIds(0), h.Transport.EventIds(2));
        Assert.NotEqual(h.Transport.Requests[0].Body, h.Transport.Requests[1].Body); // fresh nonce each time
        Assert.Equal(0, h.Client.PendingCount);
    }

    [Fact]
    public async Task BackoffGrowsWithJitter()
    {
        var h = new Harness();
        h.Transport.Script.Enqueue(new TelemetryResponse(503));
        h.Client.Foreground();
        await h.Client.FlushAsync();
        // First failure: 2 s, plus jitter 0.5 * 1 s from CountingRandom.
        Assert.Equal(TestKeys.Start + TimeSpan.FromMilliseconds(2500), h.Time.NextDue);
        await h.Client.FlushAsync(); // too early: nothing is sent
        Assert.Single(h.Transport.Requests);
    }

    [Fact]
    public async Task HonoursRetryAfterOn429()
    {
        var h = new Harness();
        h.Transport.Script.Enqueue(new TelemetryResponse(429, TimeSpan.FromSeconds(120)));
        h.Client.Foreground();
        await h.Client.FlushAsync();
        h.Time.Advance(TimeSpan.FromSeconds(119));
        Assert.Single(h.Transport.Requests);
        h.Time.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(2, h.Transport.Requests.Count);
        Assert.Equal(0, h.Client.PendingCount);
    }

    [Fact]
    public async Task PermanentErrorsDropTheBatchAndReportTheLoss()
    {
        var h = new Harness();
        h.Transport.Script.Enqueue(new TelemetryResponse(400));
        h.Client.Foreground();
        await h.Client.FlushAsync();
        Assert.Equal(0, h.Client.PendingCount);
        h.Client.Background();
        await h.Client.FlushAsync();
        var names = h.Transport.EventNames(1);
        Assert.Contains("telemetry_queue_loss", names);
        var loss = h.Transport.Batch(1).GetProperty("events").EnumerateArray().First(e => e.GetProperty("name").GetString() == "telemetry_queue_loss");
        Assert.Equal(2, loss.GetProperty("props").GetProperty("dropped_count").GetInt64());
    }

    [Fact]
    public async Task RejectedEventsInAnAcceptedBatchCountAsLoss()
    {
        var h = new Harness();
        h.Transport.Script.Enqueue(new TelemetryResponse(202, null, "{\"accepted\":1,\"duplicates\":0,\"rejected\":1}"));
        h.Client.Foreground();
        await h.Client.FlushAsync();
        h.Client.Background();
        await h.Client.FlushAsync();
        Assert.Contains("telemetry_queue_loss", h.Transport.EventNames(1));
    }

    [Fact]
    public async Task BatchesHoldAtMost25Events()
    {
        var policy = TelemetryPolicy.Default.Allow("feature_used", TelemetryProperty.OneOf("feature", "export"));
        var h = new Harness(policy);
        for (var i = 0; i < 60; i++) Assert.True(h.Client.Track("feature_used", new Dictionary<string, TelemetryValue> { ["feature"] = "export" }));
        await h.Client.FlushAsync();
        Assert.Equal(25, h.Transport.EventNames(0).Count);
        h.Time.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(new[] { 25, 25, 11 }, h.Transport.Requests.Select((_, i) => h.Transport.EventNames(i).Count));
    }

    [Fact]
    public async Task QueueSurvivesRestartWithTheSameIds()
    {
        var h = new Harness();
        h.Transport.Script.Enqueue(new TelemetryResponse(0));
        h.Client.Foreground();
        await h.Client.FlushAsync();
        var ids = h.Transport.EventIds(0);
        var reopened = h.Restart();
        h.Time.Advance(TimeSpan.FromMinutes(1));
        await reopened.FlushAsync();
        Assert.Equal(ids, h.Transport.EventIds(1));
    }

    [Fact]
    public void ActiveDayIsEmittedAcrossUtcMidnight()
    {
        var h = new Harness();
        h.Client.Foreground();
        h.Time.Advance(TimeSpan.FromHours(15)); // 10:00 to 01:00 next day UTC
        var names = Enumerable.Range(0, h.Transport.Requests.Count).SelectMany(i => h.Transport.EventNames(i)).ToList();
        Assert.Single(names, n => n == "active_day");
        h.Time.Advance(TimeSpan.FromDays(1));
        names = Enumerable.Range(0, h.Transport.Requests.Count).SelectMany(i => h.Transport.EventNames(i)).ToList();
        Assert.Equal(2, names.Count(n => n == "active_day"));
    }
}

public class BoundsTests
{
    private static Harness Offline(TelemetryPolicy? policy = null)
    {
        var h = new Harness(policy);
        h.Transport.Hang = _ => Task.FromResult(new TelemetryResponse(0));
        return h;
    }

    [Fact]
    public void QueueKeepsAtMost500Events()
    {
        var policy = TelemetryPolicy.Default.Allow("feature_used", TelemetryProperty.OneOf("feature", "export"));
        var h = Offline(policy);
        for (var i = 0; i < 600; i++) h.Client.Track("feature_used", new Dictionary<string, TelemetryValue> { ["feature"] = "export" });
        Assert.Equal(TelemetryClient.MaxEvents, h.Client.PendingCount);
        Assert.Equal(TelemetryClient.MaxEvents, JsonDocument.Parse(h.Storage.Read("queue")!).RootElement.GetArrayLength());
    }

    [Fact]
    public void QueueStaysUnder256KiB()
    {
        var policy = TelemetryPolicy.Default.Allow("feature_used",
            TelemetryProperty.OneOf("feature", new string('f', 64)), TelemetryProperty.OneOf("reason", new string('r', 64)),
            TelemetryProperty.OneOf("source", new string('s', 64)), TelemetryProperty.OneOf("result", new string('x', 64)),
            TelemetryProperty.OneOf("step", new string('t', 64)), TelemetryProperty.OneOf("placement", new string('p', 64)));
        var h = Offline(policy);
        var props = new Dictionary<string, TelemetryValue>
        {
            ["feature"] = new string('f', 64), ["reason"] = new string('r', 64), ["source"] = new string('s', 64),
            ["result"] = new string('x', 64), ["step"] = new string('t', 64), ["placement"] = new string('p', 64),
        };
        for (var i = 0; i < 500; i++) h.Client.Track("feature_used", props);
        var stored = System.Text.Encoding.UTF8.GetByteCount(h.Storage.Read("queue")!);
        Assert.InRange(stored, 1, TelemetryClient.MaxQueueBytes);
        Assert.True(h.Client.PendingCount < 500);
    }

    [Fact]
    public async Task EventsOlderThanSevenDaysArePrunedAndReported()
    {
        var h = Offline();
        h.Client.Foreground();
        h.Client.Background();
        Assert.Equal(3, h.Client.PendingCount);
        h.Client.Dispose(); // the app is closed for eight days
        h.Transport.Hang = null; // back online
        h.Time.Advance(TimeSpan.FromDays(8));
        var reopened = h.Restart();
        reopened.Foreground();
        await reopened.FlushAsync();
        var names = h.Transport.EventNames(h.Transport.Requests.Count - 1);
        Assert.DoesNotContain("first_open", names);
        Assert.Contains("telemetry_queue_loss", names);
    }

    [Fact]
    public void CorruptStoredQueueIsDiscardedNotSent()
    {
        var h = new Harness();
        h.Storage.Write("queue", "[{\"id\":\"not-a-uuid\",\"name\":\"x\"}, {\"id\":\"00000000-0000-4000-8000-0000000000ff\",\"install_id\":\"" +
            h.Client.InstallIdForPrivacy + "\",\"session_id\":\"\",\"name\":\"first_open\",\"occurred_at\":" + TestKeys.Start.ToUnixTimeMilliseconds() + ",\"props\":{\"feature\":\"C:\\\\Users\\\\x\"}}]");
        var reopened = h.Restart();
        Assert.Equal(0, reopened.PendingCount);
    }
}

public class AllowlistTests
{
    [Fact]
    public void OnlyAllowlistedEventsAndValuesAreQueued()
    {
        var policy = TelemetryPolicy.Default.Allow("feature_used", TelemetryProperty.OneOf("feature", "export", "preview"));
        var h = new Harness(policy);
        Assert.False(h.Client.Track("document_opened"));
        Assert.False(h.Client.Track(TelemetryPolicy.SessionStart)); // lifecycle events come from the client only
        Assert.True(h.Client.Track("feature_used", new Dictionary<string, TelemetryValue>
        {
            ["feature"] = "my secret project.docx",
            ["reason"] = "export",
        }));
        var json = h.Storage.Read("queue")!;
        Assert.DoesNotContain("secret", json);
        Assert.DoesNotContain("reason", json);
        Assert.True(h.Client.Track("feature_used", new Dictionary<string, TelemetryValue> { ["feature"] = "export" }));
        Assert.Contains("\"feature\":\"export\"", h.Storage.Read("queue")!);
    }
}
