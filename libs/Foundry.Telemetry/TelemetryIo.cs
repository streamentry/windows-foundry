using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

namespace Foundry.Telemetry;

/// <summary>Small named text records (consent flag, install id, queue). Implementations may throw; the client copes.</summary>
public interface ITelemetryStorage
{
    string? Read(string name);
    void Write(string name, string text);
    void Delete(string name);
}

/// <summary>One file per record in a folder of the app's local data. Writes go through a temporary file.</summary>
public sealed class FileTelemetryStorage(string directory) : ITelemetryStorage
{
    public string Directory { get; } = Path.GetFullPath(directory);

    public string? Read(string name)
    {
        var path = PathOf(name);
        return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null;
    }

    public void Write(string name, string text)
    {
        System.IO.Directory.CreateDirectory(Directory);
        var path = PathOf(name);
        var temp = path + ".tmp";
        File.WriteAllText(temp, text, new UTF8Encoding(false));
        File.Move(temp, path, overwrite: true);
    }

    public void Delete(string name)
    {
        var path = PathOf(name);
        if (File.Exists(path)) File.Delete(path);
    }

    private string PathOf(string name)
    {
        if (name.Length is 0 or > 32 || !name.All(char.IsAsciiLetterLower))
            throw new ArgumentException("Record names are 1-32 lowercase letters.", nameof(name));
        return Path.Combine(Directory, name + ".json");
    }
}

/// <summary>In-memory storage for tests and tools.</summary>
public sealed class MemoryTelemetryStorage : ITelemetryStorage
{
    private readonly Dictionary<string, string> records = new(StringComparer.Ordinal);
    public int Writes { get; private set; }
    public IReadOnlyCollection<string> Names { get { lock (records) return records.Keys.ToArray(); } }
    public string? Read(string name) { lock (records) return records.GetValueOrDefault(name); }
    public void Write(string name, string text) { lock (records) { records[name] = text; Writes++; } }
    public void Delete(string name) { lock (records) records.Remove(name); }
}

/// <summary>An HTTP outcome. Status 0 means the request did not complete (offline, timeout, cancelled).</summary>
public readonly record struct TelemetryResponse(int Status, TimeSpan? RetryAfter = null, string? Body = null);

public interface ITelemetryTransport
{
    Task<TelemetryResponse> SendAsync(Uri endpoint, byte[] body, CancellationToken cancellationToken);
}

/// <summary>POSTs the envelope with HttpClient: no cookies, no redirects, 10 second timeout.</summary>
public sealed class HttpTelemetryTransport : ITelemetryTransport
{
    private const int MaxBodyChars = 4096;
    private static readonly HttpClient Shared = new(new SocketsHttpHandler
    {
        UseCookies = false,
        AllowAutoRedirect = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    })
    { Timeout = TimeSpan.FromSeconds(10) };

    private readonly HttpClient client;
    private readonly TimeProvider time;

    public HttpTelemetryTransport(HttpClient? client = null, TimeProvider? time = null)
    {
        this.client = client ?? Shared;
        this.time = time ?? TimeProvider.System;
    }

    public async Task<TelemetryResponse> SendAsync(Uri endpoint, byte[] body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = new ByteArrayContent(body) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        var status = (int)response.StatusCode;
        var text = status == 202 ? await ReadSmallAsync(response, cancellationToken).ConfigureAwait(false) : null;
        return new TelemetryResponse(status, RetryAfter(response.Headers.RetryAfter, time.GetUtcNow()), text);
    }

    internal static TimeSpan? RetryAfter(RetryConditionHeaderValue? header, DateTimeOffset now) => header switch
    {
        { Delta: { } delta } => delta,
        { Date: { } date } => date - now > TimeSpan.Zero ? date - now : TimeSpan.Zero,
        _ => null,
    };

    private static async Task<string> ReadSmallAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var buffer = new char[MaxBodyChars];
        var read = await reader.ReadBlockAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
        return new string(buffer, 0, read);
    }
}

/// <summary>Random install, session and event ids, nonces and retry jitter. Override in tests.</summary>
public class TelemetryRandom
{
    public static TelemetryRandom Shared { get; } = new();

    /// <summary>A random version 4 UUID in lowercase.</summary>
    public virtual string NewUuid()
    {
        Span<byte> b = stackalloc byte[16];
        RandomNumberGenerator.Fill(b);
        b[6] = (byte)((b[6] & 0x0F) | 0x40);
        b[8] = (byte)((b[8] & 0x3F) | 0x80);
        var hex = Convert.ToHexString(b).ToLowerInvariant();
        return string.Create(CultureInfo.InvariantCulture,
            $"{hex[..8]}-{hex[8..12]}-{hex[12..16]}-{hex[16..20]}-{hex[20..]}");
    }

    public virtual void FillNonce(Span<byte> nonce) => RandomNumberGenerator.Fill(nonce);

    /// <summary>A value in [0, 1) for retry jitter.</summary>
    public virtual double NextDouble() => Random.Shared.NextDouble();
}
