using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Foundry.Telemetry;

namespace Foundry.Telemetry.Tests;

/// <summary>A clock whose timers fire only when the test advances time.</summary>
internal sealed class ManualTime : TimeProvider
{
    private readonly List<ManualTimer> timers = [];
    private DateTimeOffset now;

    public ManualTime(DateTimeOffset start) => now = start;

    public override DateTimeOffset GetUtcNow() => now;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new ManualTimer(this, callback, state);
        lock (timers) timers.Add(timer);
        timer.Change(dueTime, period);
        return timer;
    }

    /// <summary>Moves the clock forward, firing each due timer at its own due time, in order.</summary>
    public void Advance(TimeSpan by)
    {
        var target = now + by;
        while (true)
        {
            ManualTimer? due;
            lock (timers) due = timers.Where(t => t.DueAt is { } at && at <= target).OrderBy(t => t.DueAt).FirstOrDefault();
            if (due is null) break;
            if (due.DueAt > now) now = due.DueAt.Value;
            due.Fire();
        }
        now = target;
    }

    /// <summary>The earliest pending timer, if any.</summary>
    public DateTimeOffset? NextDue { get { lock (timers) return timers.Select(t => t.DueAt).Where(d => d is not null).Min(); } }

    internal void Remove(ManualTimer timer) { lock (timers) timers.Remove(timer); }

    internal sealed class ManualTimer(ManualTime owner, TimerCallback callback, object? state) : ITimer
    {
        public DateTimeOffset? DueAt { get; private set; }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            DueAt = dueTime == Timeout.InfiniteTimeSpan ? null : owner.now + dueTime;
            return true;
        }

        public void Fire()
        {
            DueAt = null;
            callback(state);
        }

        public void Dispose() { DueAt = null; owner.Remove(this); }
        public ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
    }
}

/// <summary>Deterministic ids, nonces and jitter.</summary>
internal sealed class CountingRandom(double jitter = 0.5) : TelemetryRandom
{
    private int next;
    private int nonces;
    public override string NewUuid() => $"00000000-0000-4000-8000-{Interlocked.Increment(ref next):x12}";
    public override void FillNonce(Span<byte> nonce)
    {
        var n = Interlocked.Increment(ref nonces);
        for (var i = 0; i < nonce.Length; i++) nonce[i] = (byte)(n + i);
    }
    public override double NextDouble() => jitter;
}

/// <summary>Records each request and answers from a script (202 when the script is empty).</summary>
internal sealed class ScriptedTransport : ITelemetryTransport
{
    public readonly List<(Uri Endpoint, byte[] Body)> Requests = [];
    public readonly Queue<TelemetryResponse> Script = new();
    public Func<CancellationToken, Task<TelemetryResponse>>? Hang;

    public Task<TelemetryResponse> SendAsync(Uri endpoint, byte[] body, CancellationToken cancellationToken)
    {
        Requests.Add((endpoint, body));
        if (Hang is not null) return Hang(cancellationToken);
        return Task.FromResult(Script.Count > 0 ? Script.Dequeue() : new TelemetryResponse(202, null, "{\"accepted\":1}"));
    }

    /// <summary>The decrypted batch of request <paramref name="index"/>.</summary>
    public JsonElement Batch(int index) => TestKeys.Open(Requests[index].Body);

    public IReadOnlyList<string> EventNames(int index) =>
        Batch(index).GetProperty("events").EnumerateArray().Select(e => e.GetProperty("name").GetString()!).ToList();

    public IReadOnlyList<string> EventIds(int index) =>
        Batch(index).GetProperty("events").EnumerateArray().Select(e => e.GetProperty("id").GetString()!).ToList();
}

internal static class TestKeys
{
    // The deterministic test-only key from sdk/protocol/vector.json. Never a real key.
    public const string Key = "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8";
    public const string App = "windowsfoundry.sample";
    public static readonly DateTimeOffset Start = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);

    public static TelemetryOptions Options(string environment = "production") =>
        TelemetryOptions.Create("https://telemetry.example.test", Key, "v1", App, environment,
            new TelemetryMetadata { Version = "1.2.3", Os = "10.0.26100.0", Device = "desktop", Locale = "en-US", Arch = "x64", Distribution = "direct" })!;

    public static JsonElement Open(byte[] body)
    {
        using var outer = JsonDocument.Parse(body);
        var root = outer.RootElement;
        var nonce = Decode(root.GetProperty("nonce").GetString()!);
        var sealedBytes = Decode(root.GetProperty("ciphertext").GetString()!);
        var kid = root.GetProperty("kid").GetString()!;
        var clear = new byte[sealedBytes.Length - 16];
        using var aes = new AesGcm(Decode(Key), 16);
        aes.Decrypt(nonce, sealedBytes.AsSpan(0, clear.Length), sealedBytes.AsSpan(clear.Length), clear,
            Encoding.UTF8.GetBytes("telemetry:v1:" + kid + ":POST:/v1/ingest"));
        return JsonDocument.Parse(clear).RootElement.Clone();
    }

    public static byte[] Decode(string value)
    {
        var s = value.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
    }
}

/// <summary>A client wired to fakes, plus helpers to restart it on the same storage.</summary>
internal sealed class Harness
{
    public readonly ManualTime Time = new(TestKeys.Start);
    public readonly MemoryTelemetryStorage Storage = new();
    public readonly ScriptedTransport Transport = new();
    public readonly CountingRandom Random = new();
    public TelemetryClient Client;

    public Harness(TelemetryPolicy? policy = null, TelemetryOptions? options = null)
    {
        Policy = policy;
        OptionsUsed = options ?? TestKeys.Options();
        Client = Create();
    }

    public TelemetryPolicy? Policy { get; }
    public TelemetryOptions OptionsUsed { get; }

    public TelemetryClient Create() => new(OptionsUsed, Storage, Transport, Time, Random, Policy);

    /// <summary>Simulates closing and reopening the app.</summary>
    public TelemetryClient Restart()
    {
        Client.Dispose();
        Client = Create();
        return Client;
    }

    public IReadOnlyList<string> QueuedNames()
    {
        var json = Storage.Read("queue");
        if (json is null) return [];
        return JsonDocument.Parse(json).RootElement.EnumerateArray().Select(e => e.GetProperty("name").GetString()!).ToList();
    }
}
