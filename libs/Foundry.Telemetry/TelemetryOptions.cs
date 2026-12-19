using System.Text.RegularExpressions;

namespace Foundry.Telemetry;

/// <summary>Coarse, non-identifying build and device facts sent with each batch. Invalid values are left out.</summary>
public sealed record TelemetryMetadata
{
    public string? Version { get; init; }
    public string? Os { get; init; }
    public string? Device { get; init; }
    public string? Locale { get; init; }
    public string? Arch { get; init; }
    /// <summary>direct, microsoft_store or another value the service knows.</summary>
    public string? Distribution { get; init; }
}

/// <summary>
/// Validated client configuration. Build it with <see cref="Create"/>; anything invalid yields null, and a client
/// without options sends and stores nothing. <see cref="ToString"/> never shows the key.
/// </summary>
public sealed partial class TelemetryOptions
{
    public const string DefaultKeyId = "v1";
    public const string Platform = "windows";
    public const string SdkVersion = "dotnet-foundry-1.0.0";

    private static readonly HashSet<string> Environments = new(StringComparer.Ordinal) { "production", "development", "staging" };
    private static readonly HashSet<string> Distributions = new(StringComparer.Ordinal)
    {
        "app_store", "google_play", "direct", "microsoft_store", "steam", "testflight", "other", "unknown",
    };

    private TelemetryOptions(Uri ingestUri, byte[] key, string keyId, string app, string environment, TelemetryMetadata metadata)
    {
        IngestUri = ingestUri;
        Key = key;
        KeyId = keyId;
        App = app;
        Environment = environment;
        Metadata = metadata;
    }

    /// <summary>The full <c>https://host/v1/ingest</c> URL.</summary>
    public Uri IngestUri { get; }
    internal byte[] Key { get; }
    public string KeyId { get; }
    /// <summary>Lowercase stable app id, one per app (from app.foundry.json).</summary>
    public string App { get; }
    public string Environment { get; }
    public TelemetryMetadata Metadata { get; }

    /// <param name="endpoint">An https origin such as <c>https://telemetry.example.com</c>, or the full ingest URL.</param>
    /// <param name="key">The ingestion key: 32 bytes as unpadded base64url (43 characters).</param>
    public static TelemetryOptions? Create(string? endpoint, string? key, string? keyId, string? app, string? environment,
        TelemetryMetadata? metadata = null)
    {
        var uri = IngestUriFrom(endpoint);
        var raw = Base64Url.Decode(key?.Trim());
        var kid = string.IsNullOrWhiteSpace(keyId) ? DefaultKeyId : keyId.Trim();
        if (uri is null || raw is not { Length: TelemetryEnvelope.KeyBytes } || !TelemetryEnvelope.IsKeyId(kid)) return null;
        if (app is null || !AppId().IsMatch(app) || environment is null || !Environments.Contains(environment)) return null;
        var m = metadata ?? new TelemetryMetadata();
        var clean = new TelemetryMetadata
        {
            Version = Code(m.Version),
            Os = Code(m.Os),
            Device = Code(m.Device),
            Locale = m.Locale is { } l && LocaleCode().IsMatch(l) ? l : null,
            Arch = Code(m.Arch),
            Distribution = m.Distribution is { } d && Distributions.Contains(d) ? d : null,
        };
        return new TelemetryOptions(uri, raw, kid, app, environment, clean);
    }

    /// <summary>Accepts an https origin (optionally with a trailing slash) or the full ingest URL; nothing else.</summary>
    public static Uri? IngestUriFrom(string? endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint) ||
            !Uri.TryCreate(endpoint.Trim(), UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || string.IsNullOrEmpty(uri.Host) ||
            uri.UserInfo.Length > 0 || uri.Query.Length > 0 || uri.Fragment.Length > 0)
            return null;
        var path = uri.AbsolutePath.TrimEnd('/');
        if (path.Length != 0 && path != TelemetryEnvelope.IngestPath) return null;
        return new UriBuilder(uri) { Path = TelemetryEnvelope.IngestPath }.Uri;
    }

    public override string ToString() => $"TelemetryOptions(host: {IngestUri.Host}, kid: {KeyId}, key: <redacted>, app: {App}, environment: {Environment})";

    private static string? Code(string? value) => TelemetryPolicy.IsIdentifier(value) ? value : null;

    [GeneratedRegex("^[a-z0-9][a-z0-9._-]{0,127}\\z", RegexOptions.CultureInvariant)]
    private static partial Regex AppId();

    [GeneratedRegex("^[a-zA-Z0-9-]{1,24}\\z", RegexOptions.CultureInvariant)]
    private static partial Regex LocaleCode();
}
