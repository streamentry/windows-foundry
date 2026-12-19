using System.Globalization;
using System.Text.Json;

namespace Foundry.Telemetry;

/// <summary>
/// Usage statistics client for one app and environment (telemetry repo: docs/FACTORY.md, sdk/NATIVE.md).
///
/// - Default on: with valid options it is enabled on first launch, with no prompt, until the user turns it off.
///   Without options (a build without telemetry configuration) it is a no-op that never touches storage or network.
/// - Sends only allowlisted events (<see cref="TelemetryPolicy"/>): first_open, session_start, session_end,
///   active_day, telemetry_queue_loss, plus coarse events an app explicitly allows. Never content or file data.
/// - Random install, session and event UUIDs; no hardware, advertising or account id.
/// - Queue bounded to 500 events, 256 KiB and 7 days, persisted in storage; batches of at most 25 events and 16 KiB.
/// - Retries with exponential backoff, jitter and Retry-After. Event ids stay the same across retries.
/// - <see cref="SetEnabled"/>(false) wipes the queue and install id, records the choice and cancels an in-flight send.
/// - Every public member is best effort and never throws; the app never waits for telemetry.
/// </summary>
public sealed class TelemetryClient : IDisposable
{
    public const int MaxEvents = 500;
    public const int MaxQueueBytes = 256 * 1024;
    public const int MaxBatchEvents = 25;
    public static readonly TimeSpan MaxEventAge = TimeSpan.FromDays(7);
    internal const string ConsentRecord = "consent";
    internal const string InstallRecord = "install";
    internal const string QueueRecord = "queue";
    internal const string OptedOut = "off";

    private const long DayMs = 86_400_000;
    private const long FutureToleranceMs = 300_000;
    private static readonly TimeSpan SendDelay = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan NextBatchDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan DefaultRetryAfter = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan MaxRetryAfter = TimeSpan.FromDays(1);
    private const double SendJitterMs = 2000;
    private const long MaxBackoffMs = 3_600_000;

    private readonly TelemetryOptions? options;
    private readonly ITelemetryStorage storage;
    private readonly ITelemetryTransport transport;
    private readonly TimeProvider time;
    private readonly TelemetryRandom random;
    private readonly TelemetryPolicy policy;
    private readonly object gate = new();

    private List<TelemetryEvent> queue = [];
    private string installId = "";
    private string sessionId = "";
    private string activeDay = "";
    private bool consent;
    private bool foreground;
    private bool sessionOpen;
    private bool faulted;
    private bool disposed;
    private long sessionStartedMs;
    private int losses;
    private int failures;
    private long retryAtMs;
    private int generation;
    private bool inFlight;
    private CancellationTokenSource? sending;
    private ITimer? flushTimer;
    private long flushDueMs;
    private ITimer? dayTimer;

    public TelemetryClient(TelemetryOptions? options, ITelemetryStorage storage, ITelemetryTransport transport,
        TimeProvider? time = null, TelemetryRandom? random = null, TelemetryPolicy? policy = null)
    {
        this.options = TelemetryEnvelope.IsSupported ? options : null;
        this.storage = storage;
        this.transport = transport;
        this.time = time ?? TimeProvider.System;
        this.random = random ?? TelemetryRandom.Shared;
        this.policy = policy ?? TelemetryPolicy.Default;
        if (this.options is null) return; // unconfigured: never read or write storage
        lock (gate) Load();
    }

    /// <summary>A client for a build without telemetry configuration: it stores and sends nothing.</summary>
    public static TelemetryClient Unconfigured() => new(null, new MemoryTelemetryStorage(), NoTransport.Instance);

    /// <summary>True when this build has valid telemetry configuration. The Settings switch is disabled otherwise.</summary>
    public bool Available => options is not null && !faulted;

    /// <summary>True when statistics are being collected: available and not turned off by the user.</summary>
    public bool Enabled { get { lock (gate) return IsOn; } }

    public int PendingCount { get { lock (gate) return queue.Count; } }

    public TelemetryOptions? Options => options;

    /// <summary>Show only through an explicit user privacy action; never log it or send it to support.</summary>
    public string? InstallIdForPrivacy { get { lock (gate) return IsOn ? installId : null; } }

    private bool IsOn => options is not null && !faulted && !disposed && consent;

    /// <summary>The app is in use: opens a session (session_start) and schedules a send of anything queued.</summary>
    public void Foreground() => Guard(() =>
    {
        foreground = true;
        OpenSession();
    });

    /// <summary>The app is closing or going away: closes the session (session_end) and tries to send right away.</summary>
    public void Background() => Guard(() =>
    {
        foreground = false;
        if (!IsOn || !sessionOpen) return;
        var now = NowMs();
        sessionOpen = false;
        StopDayTimer();
        Enqueue(TelemetryPolicy.SessionEnd, new Dictionary<string, TelemetryValue>
        {
            ["duration_seconds"] = Math.Max(0L, (long)Math.Round((now - sessionStartedMs) / 1000.0)),
        }, TimeSpan.Zero);
        sessionId = "";
    });

    /// <summary>Emits active_day when a session stays open across UTC midnight. Called by an internal timer.</summary>
    public void Heartbeat() => Guard(() =>
    {
        if (!IsOn || !sessionOpen) return;
        var today = UtcDay(NowMs());
        if (today != activeDay)
        {
            activeDay = today;
            Enqueue(TelemetryPolicy.ActiveDay, null, SendDelay);
        }
        StartDayTimer();
    });

    /// <summary>Queues an app event the policy allows. Returns false when it was refused or telemetry is off.</summary>
    public bool Track(string name, IEnumerable<KeyValuePair<string, TelemetryValue>>? properties = null)
    {
        try
        {
            lock (gate)
            {
                if (!IsOn || !policy.IsAppEvent(name)) return false;
                var clean = policy.Clean(name, properties);
                if (clean is null) return false;
                Enqueue(name, clean, SendDelay);
                return true;
            }
        }
        catch (Exception) { return false; }
    }

    /// <summary>
    /// The user's choice, kept across restarts. Off clears the queue and install id and cancels a send in flight;
    /// on again starts a new install id (first_open) and, if the app is in use, a new session.
    /// </summary>
    public void SetEnabled(bool enabled)
    {
        CancellationTokenSource? cancel = null;
        Guard(() => cancel = ApplyChoice(enabled));
        try { cancel?.Cancel(); } // outside the gate: a cancelled send finishes under the gate
        catch (Exception) { /* already finished */ }
    }

    private CancellationTokenSource? ApplyChoice(bool enabled)
    {
        if (options is null || faulted) return null;
        if (!enabled)
        {
            generation++;
            var cancel = sending;
            sending = null;
            consent = false;
            queue = [];
            installId = "";
            sessionId = "";
            sessionOpen = false;
            losses = 0;
            failures = 0;
            retryAtMs = 0;
            StopTimers();
            storage.Write(ConsentRecord, OptedOut);
            storage.Delete(QueueRecord);
            storage.Delete(InstallRecord);
            return cancel;
        }
        if (consent) return null;
        consent = true;
        storage.Delete(ConsentRecord);
        NewInstall();
        if (foreground) OpenSession();
        return null;
    }

    /// <summary>Sends one batch if one is due. Safe to call at any time; concurrent calls do not double-send.</summary>
    public async Task FlushAsync()
    {
        Batch? batch;
        lock (gate)
        {
            try { batch = Prepare(); }
            catch (Exception) { batch = null; }
        }
        if (batch is null) return;
        TelemetryResponse response;
        try { response = await transport.SendAsync(options!.IngestUri, batch.Body, batch.Cancel.Token).ConfigureAwait(false); }
        catch (Exception) { response = new TelemetryResponse(0); }
        lock (gate)
        {
            try { Finish(batch, response); }
            catch (Exception) { /* best effort: state stays consistent, the next flush retries */ }
        }
    }

    public void Dispose()
    {
        CancellationTokenSource? cancel;
        lock (gate)
        {
            disposed = true;
            cancel = sending;
            sending = null;
            StopTimers();
        }
        try { cancel?.Cancel(); }
        catch (Exception) { /* already finished */ }
    }

    // ---- state changes, always under the gate --------------------------------------------------------------------

    private void Guard(Action action)
    {
        try { lock (gate) action(); }
        catch (Exception) { /* storage or clock failure: telemetry never breaks the app */ }
    }

    private void Load()
    {
        try
        {
            consent = storage.Read(ConsentRecord) != OptedOut;
            if (!consent)
            {
                storage.Delete(QueueRecord);
                storage.Delete(InstallRecord);
                return;
            }
            installId = storage.Read(InstallRecord)?.Trim() ?? "";
            if (!IsUuid(installId))
            {
                NewInstall();
                return;
            }
            queue = ReadQueue(storage.Read(QueueRecord), installId);
            Prune(NowMs());
            Persist();
        }
        catch (Exception)
        {
            faulted = true; // unreadable storage: stay off for this run rather than guess
            queue = [];
        }
    }

    private void NewInstall()
    {
        installId = random.NewUuid();
        queue = [];
        storage.Write(InstallRecord, installId);
        Enqueue(TelemetryPolicy.FirstOpen, null, SendDelay);
    }

    private void OpenSession()
    {
        if (!IsOn || sessionOpen) return;
        sessionOpen = true;
        sessionStartedMs = NowMs();
        sessionId = random.NewUuid();
        activeDay = UtcDay(sessionStartedMs);
        Enqueue(TelemetryPolicy.SessionStart, null, SendDelay);
        StartDayTimer();
    }

    private void Enqueue(string name, Dictionary<string, TelemetryValue>? props, TimeSpan delay)
    {
        var clean = policy.Clean(name, props) ?? throw new InvalidOperationException("Event not allowed: " + name);
        var now = NowMs();
        queue.Add(new TelemetryEvent
        {
            Id = random.NewUuid(),
            InstallId = installId,
            SessionId = sessionId,
            Name = name,
            OccurredAt = now,
            Props = clean,
        });
        Prune(now);
        Persist();
        ScheduleFlush(delay == TimeSpan.Zero ? delay : delay + TimeSpan.FromMilliseconds(random.NextDouble() * SendJitterMs));
    }

    /// <summary>Drops expired, future-dated and excess events (oldest first) and counts them as losses.</summary>
    private void Prune(long now)
    {
        var before = queue.Count;
        var today = UtcDay(now);
        queue.RemoveAll(e => e.OccurredAt < now - (long)MaxEventAge.TotalMilliseconds ||
                             e.OccurredAt > now + FutureToleranceMs ||
                             string.CompareOrdinal(UtcDay(e.OccurredAt), today) > 0);
        if (queue.Count > MaxEvents) queue.RemoveRange(0, queue.Count - MaxEvents);
        var sizes = queue.Select(e => JsonSerializer.SerializeToUtf8Bytes(e, TelemetryJsonContext.Default.TelemetryEvent).Length).ToList();
        long total = 2 + sizes.Sum() + Math.Max(0, sizes.Count - 1);
        var drop = 0;
        while (drop < sizes.Count && total > MaxQueueBytes)
        {
            total -= sizes[drop] + (sizes.Count - drop > 1 ? 1 : 0);
            drop++;
        }
        if (drop > 0) queue.RemoveRange(0, drop);
        losses += before - queue.Count;
    }

    private void Persist()
    {
        try { storage.Write(QueueRecord, JsonSerializer.Serialize(queue, TelemetryJsonContext.Default.ListTelemetryEvent)); }
        catch (Exception) { /* keep the queue in memory; the next write tries again */ }
    }

    private Batch? Prepare()
    {
        if (!IsOn || inFlight || queue.Count == 0) return null;
        var now = NowMs();
        if (now < retryAtMs)
        {
            ScheduleFlush(TimeSpan.FromMilliseconds(retryAtMs - now));
            return null;
        }
        Prune(now);
        if (losses > 0)
        {
            var dropped = losses;
            losses = 0;
            Enqueue(TelemetryPolicy.QueueLoss, new Dictionary<string, TelemetryValue> { ["dropped_count"] = dropped }, NextBatchDelay);
        }
        if (queue.Count == 0) return null;
        var take = Math.Min(MaxBatchEvents, queue.Count);
        var clear = Clear(queue.GetRange(0, take));
        while (take > 1 && clear.Length > TelemetryEnvelope.MaxClearBytes)
            clear = Clear(queue.GetRange(0, --take));
        if (clear.Length > TelemetryEnvelope.MaxClearBytes)
        {
            queue.RemoveAt(0); // one event the service can never accept
            losses++;
            Persist();
            ScheduleFlush(NextBatchDelay);
            return null;
        }
        Span<byte> nonce = stackalloc byte[TelemetryEnvelope.NonceBytes];
        random.FillNonce(nonce);
        var body = TelemetryEnvelope.Seal(clear, options!.Key, options.KeyId, nonce);
        inFlight = true;
        sending = new CancellationTokenSource();
        return new Batch(queue.Take(take).Select(e => e.Id).ToHashSet(StringComparer.Ordinal), body, generation, sending);
    }

    private void Finish(Batch batch, TelemetryResponse response)
    {
        inFlight = false;
        if (ReferenceEquals(sending, batch.Cancel)) sending = null;
        if (batch.Generation != generation || !IsOn) return; // the user turned it off meanwhile: forget the result
        var now = NowMs();
        switch (response.Status)
        {
            case 202:
                losses += Math.Min(batch.Ids.Count, Rejected(response.Body));
                Acknowledge(batch);
                break;
            case 400 or 413 or 415:
                losses += batch.Ids.Count; // permanent batch error: resending would repeat it
                Acknowledge(batch);
                break;
            case 429:
                var wait = response.RetryAfter is { } after && after > TimeSpan.Zero ? after : DefaultRetryAfter;
                retryAtMs = now + (long)Math.Min(wait.TotalMilliseconds, MaxRetryAfter.TotalMilliseconds);
                ScheduleFlush(TimeSpan.FromMilliseconds(retryAtMs - now));
                break;
            default:
                failures++;
                var backoff = Math.Min(MaxBackoffMs, 1000L << Math.Min(failures, 12)) + (long)(random.NextDouble() * 1000);
                var hinted = response.RetryAfter is { } hint ? (long)Math.Min(hint.TotalMilliseconds, MaxRetryAfter.TotalMilliseconds) : 0;
                retryAtMs = now + Math.Max(backoff, hinted);
                ScheduleFlush(TimeSpan.FromMilliseconds(retryAtMs - now));
                break;
        }
    }

    private void Acknowledge(Batch batch)
    {
        queue.RemoveAll(e => batch.Ids.Contains(e.Id));
        failures = 0;
        retryAtMs = 0;
        Persist();
        if (queue.Count > 0) ScheduleFlush(NextBatchDelay);
    }

    private byte[] Clear(List<TelemetryEvent> events)
    {
        var o = options!;
        return JsonSerializer.SerializeToUtf8Bytes(new IngestBatch
        {
            App = o.App,
            Environment = o.Environment,
            Platform = TelemetryOptions.Platform,
            Version = o.Metadata.Version,
            Os = o.Metadata.Os,
            Device = o.Metadata.Device,
            Locale = o.Metadata.Locale,
            Arch = o.Metadata.Arch,
            Distribution = o.Metadata.Distribution,
            SdkVersion = TelemetryOptions.SdkVersion,
            Events = events,
        }, TelemetryJsonContext.Default.IngestBatch);
    }

    // ---- timers --------------------------------------------------------------------------------------------------

    private void ScheduleFlush(TimeSpan delay)
    {
        if (!IsOn || queue.Count == 0) return;
        var now = NowMs();
        var due = Math.Max(now + (long)delay.TotalMilliseconds, retryAtMs);
        if (flushTimer is not null && flushDueMs != 0 && flushDueMs <= due) return; // an earlier send is already planned
        flushDueMs = due;
        flushTimer ??= time.CreateTimer(_ => OnFlushTimer(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        flushTimer.Change(TimeSpan.FromMilliseconds(Math.Max(0, due - now)), Timeout.InfiniteTimeSpan);
    }

    private void OnFlushTimer()
    {
        lock (gate) flushDueMs = 0;
        _ = FlushAsync();
    }

    /// <summary>One wake-up per UTC day while a session is open, not a polling heartbeat.</summary>
    private void StartDayTimer()
    {
        var now = NowMs();
        var next = (now / DayMs + 1) * DayMs + 1000 - now;
        dayTimer ??= time.CreateTimer(_ => Heartbeat(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        dayTimer.Change(TimeSpan.FromMilliseconds(next), Timeout.InfiniteTimeSpan);
    }

    private void StopDayTimer()
    {
        dayTimer?.Dispose();
        dayTimer = null;
    }

    private void StopTimers()
    {
        StopDayTimer();
        flushTimer?.Dispose();
        flushTimer = null;
        flushDueMs = 0;
    }

    // ---- helpers -------------------------------------------------------------------------------------------------

    private long NowMs() => time.GetUtcNow().ToUnixTimeMilliseconds();

    private static string UtcDay(long ms) =>
        DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    internal static bool IsUuid(string? s) =>
        s is { Length: 36 } && s[14] == '4' && s[19] is '8' or '9' or 'a' or 'b' &&
        s.Select((c, i) => i is 8 or 13 or 18 or 23 ? c == '-' : char.IsAsciiHexDigitLower(c) || char.IsAsciiDigit(c)).All(ok => ok);

    private static List<TelemetryEvent> ReadQueue(string? json, string install)
    {
        if (string.IsNullOrEmpty(json)) return [];
        List<TelemetryEvent>? saved;
        try { saved = JsonSerializer.Deserialize(json, TelemetryJsonContext.Default.ListTelemetryEvent); }
        catch (JsonException) { return []; }
        return (saved ?? [])
            .Where(e => e is not null && IsUuid(e.Id) && e.InstallId == install && TelemetryPolicy.IsIdentifier(e.Name) &&
                        e.OccurredAt > 0 && (e.SessionId.Length == 0 || IsUuid(e.SessionId)) &&
                        e.Props is not null && e.Props.Count <= TelemetryPolicy.MaxProperties &&
                        e.Props.All(p => TelemetryPolicy.ServerPropertyKeys.Contains(p.Key) && TelemetryPolicy.IsSafeValue(p.Value)))
            .GroupBy(e => e.Id, StringComparer.Ordinal).Select(g => g.First())
            .TakeLast(MaxEvents)
            .ToList();
    }

    private static int Rejected(string? body)
    {
        if (string.IsNullOrEmpty(body)) return 0;
        try { return Math.Max(0, JsonSerializer.Deserialize(body, TelemetryJsonContext.Default.IngestAck)?.Rejected ?? 0); }
        catch (JsonException) { return 0; }
    }

    private sealed record Batch(HashSet<string> Ids, byte[] Body, int Generation, CancellationTokenSource Cancel);

    private sealed class NoTransport : ITelemetryTransport
    {
        public static readonly NoTransport Instance = new();
        public Task<TelemetryResponse> SendAsync(Uri endpoint, byte[] body, CancellationToken cancellationToken) =>
            Task.FromResult(new TelemetryResponse(0));
    }
}
