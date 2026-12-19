using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Foundry.Telemetry;
using Xunit;

namespace Foundry.Telemetry.Tests;

public class EnvelopeTests
{
    private static JsonElement Vector()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "vector.json");
        return JsonDocument.Parse(File.ReadAllText(path)).RootElement.Clone();
    }

    // The service decrypts with WebCrypto; this vector was produced by Node/OpenSSL. Matching it byte for byte is the
    // only proof short of a live request that this client's ciphertext, tag order, AAD and base64url are right.
    [Fact]
    public void ReproducesTheCrossLanguageVectorByteForByte()
    {
        var v = Vector();
        var kid = v.GetProperty("kid").GetString()!;
        var nonce = TestKeys.Decode(v.GetProperty("nonce").GetString()!);
        var body = TelemetryEnvelope.Seal(Encoding.UTF8.GetBytes(v.GetProperty("plaintext").GetString()!),
            TestKeys.Decode(v.GetProperty("key").GetString()!), kid, nonce);

        var expected = "{\"v\":1,\"kid\":\"" + kid + "\",\"nonce\":\"" + v.GetProperty("nonce").GetString() +
                       "\",\"ciphertext\":\"" + v.GetProperty("ciphertext").GetString() + "\"}";
        Assert.Equal(expected, Encoding.UTF8.GetString(body));
        Assert.Equal(v.GetProperty("aad").GetString(), Encoding.UTF8.GetString(TelemetryEnvelope.AdditionalData(kid)));
    }

    [Fact]
    public void SealedBodyDecryptsWithTheSameKeyOnly()
    {
        var clear = Encoding.UTF8.GetBytes("{\"app\":\"a\",\"events\":[]}");
        var nonce = new byte[12];
        var body = TelemetryEnvelope.Seal(clear, TestKeys.Decode(TestKeys.Key), "v1", nonce);
        Assert.Equal("a", TestKeys.Open(body).GetProperty("app").GetString());

        var outer = JsonDocument.Parse(body).RootElement;
        var sealedBytes = TestKeys.Decode(outer.GetProperty("ciphertext").GetString()!);
        Assert.Equal(clear.Length + 16, sealedBytes.Length);
        using var wrong = new AesGcm(new byte[32], 16);
        Assert.ThrowsAny<CryptographicException>(() => wrong.Decrypt(nonce, sealedBytes.AsSpan(0, clear.Length),
            sealedBytes.AsSpan(clear.Length), new byte[clear.Length], TelemetryEnvelope.AdditionalData("v1")));
    }

    [Fact]
    public void RefusesInputsTheServiceWouldReject()
    {
        var key = TestKeys.Decode(TestKeys.Key);
        Assert.Throws<ArgumentException>(() => TelemetryEnvelope.Seal(new byte[16385], key, "v1", new byte[12]));
        Assert.Throws<ArgumentException>(() => TelemetryEnvelope.Seal([], new byte[16], "v1", new byte[12]));
        Assert.Throws<ArgumentException>(() => TelemetryEnvelope.Seal([], key, "bad kid", new byte[12]));
        Assert.Throws<ArgumentException>(() => TelemetryEnvelope.Seal([], key, "v1", new byte[8]));
        Assert.True(TelemetryEnvelope.IsKeyId(new string('a', 32)));
        Assert.False(TelemetryEnvelope.IsKeyId(new string('a', 33)));
    }
}

public class OptionsTests
{
    [Theory]
    [InlineData("https://telemetry.example.test", "https://telemetry.example.test/v1/ingest")]
    [InlineData("https://telemetry.example.test/", "https://telemetry.example.test/v1/ingest")]
    [InlineData(" https://telemetry.example.test/v1/ingest ", "https://telemetry.example.test/v1/ingest")]
    [InlineData("https://telemetry.example.test:8443", "https://telemetry.example.test:8443/v1/ingest")]
    public void AcceptsAnOriginOrTheFullIngestUrl(string endpoint, string expected) =>
        Assert.Equal(expected, TelemetryOptions.IngestUriFrom(endpoint)!.ToString());

    // HTTPS is mandatory, and a typo must not send statistics somewhere unexpected.
    [Theory]
    [InlineData("http://telemetry.example.test")]
    [InlineData("telemetry.example.test")]
    [InlineData("https://telemetry.example.test/other")]
    [InlineData("https://telemetry.example.test/?x=1")]
    [InlineData("https://user:pass@telemetry.example.test")]
    [InlineData("")]
    public void RejectsOtherEndpoints(string endpoint) => Assert.Null(TelemetryOptions.IngestUriFrom(endpoint));

    [Fact]
    public void InvalidConfigurationMeansNoTelemetry()
    {
        const string ok = "https://telemetry.example.test";
        Assert.NotNull(TelemetryOptions.Create(ok, TestKeys.Key, null, TestKeys.App, "production"));
        Assert.Equal("v1", TelemetryOptions.Create(ok, TestKeys.Key, " ", TestKeys.App, "production")!.KeyId);
        Assert.Null(TelemetryOptions.Create(ok, TestKeys.Key + "A", "v1", TestKeys.App, "production")); // not 32 bytes
        Assert.Null(TelemetryOptions.Create(ok, TestKeys.Key.Replace('A', '+'), "v1", TestKeys.App, "production")); // not base64url
        Assert.Null(TelemetryOptions.Create(ok, TestKeys.Key, "v 1", TestKeys.App, "production"));
        Assert.Null(TelemetryOptions.Create(ok, TestKeys.Key, "v1", "WindowsFoundry.Sample", "production")); // must be lowercase
        Assert.Null(TelemetryOptions.Create(ok, TestKeys.Key, "v1", TestKeys.App + "\n", "production"));
        Assert.Null(TelemetryOptions.Create(ok, TestKeys.Key, "v1", TestKeys.App, "prod"));
        Assert.Null(TelemetryOptions.Create(null, TestKeys.Key, "v1", TestKeys.App, "production"));
    }

    [Fact]
    public void MetadataThatIsNotACodeIsLeftOut()
    {
        var o = TelemetryOptions.Create("https://t.example.test", TestKeys.Key, "v1", TestKeys.App, "development",
            new TelemetryMetadata { Version = "1.0.0+abc def", Os = "10.0.26100.0", Locale = "en-US", Distribution = "somewhere" })!;
        Assert.Null(o.Metadata.Version);
        Assert.Equal("10.0.26100.0", o.Metadata.Os);
        Assert.Equal("en-US", o.Metadata.Locale);
        Assert.Null(o.Metadata.Distribution);
    }

    [Fact]
    public void ToStringNeverShowsTheKey()
    {
        var text = TestKeys.Options().ToString();
        Assert.DoesNotContain(TestKeys.Key, text);
        Assert.Contains("redacted", text);
    }

    // The build injects configuration as assembly metadata; a build without it must get no telemetry at all.
    [Fact]
    public void BuildMetadataDecidesWhetherTelemetryExists()
    {
        var device = new TelemetryMetadata { Version = "1.0.0", Os = "10.0.26100.0", Device = "desktop", Locale = "de-DE", Arch = "arm64" };
        Assert.Null(FoundryTelemetry.OptionsFrom(new Dictionary<string, string>(), TestKeys.App, device));
        Assert.Null(FoundryTelemetry.OptionsFrom(new Dictionary<string, string> { [FoundryTelemetry.EndpointKey] = "https://t.example.test" }, TestKeys.App, device));
        var meta = new Dictionary<string, string>
        {
            [FoundryTelemetry.EndpointKey] = "https://t.example.test",
            [FoundryTelemetry.KeyKey] = TestKeys.Key,
        };
        var dev = FoundryTelemetry.OptionsFrom(meta, TestKeys.App, device)!;
        Assert.Equal("development", dev.Environment); // only release CI says production
        Assert.Equal("v1", dev.KeyId);
        Assert.Equal("direct", dev.Metadata.Distribution);
        meta[FoundryTelemetry.EnvironmentKey] = "production";
        meta[FoundryTelemetry.DistributionKey] = "microsoft_store";
        meta[FoundryTelemetry.KeyIdKey] = "k2";
        var release = FoundryTelemetry.OptionsFrom(meta, TestKeys.App, device)!;
        Assert.Equal("production", release.Environment);
        Assert.Equal("microsoft_store", release.Metadata.Distribution);
        Assert.Equal("k2", release.KeyId);
    }

    [Fact]
    public void UnconfiguredFactoryClientIsOff()
    {
        // This test assembly carries no FoundryTelemetry* metadata, like a local or pull-request build.
        var client = FoundryTelemetry.Create(TestKeys.App, "sample-app", typeof(OptionsTests).Assembly);
        Assert.False(client.Available);
        Assert.False(client.Enabled);
        Assert.False(client.Track("anything"));
    }
}

public class PolicyTests
{
    [Fact]
    public void AppEventsMustUseServiceKeysAndEnumeratedValues()
    {
        Assert.Throws<ArgumentException>(() => TelemetryProperty.OneOf("file_name", "a"));
        Assert.Throws<ArgumentException>(() => TelemetryProperty.OneOf("feature"));
        Assert.Throws<ArgumentException>(() => TelemetryProperty.OneOf("feature", "has space"));
        Assert.Throws<ArgumentException>(() => TelemetryPolicy.Default.Allow(TelemetryPolicy.SessionStart));
        Assert.Throws<ArgumentException>(() => TelemetryPolicy.Default.Allow("bad name"));
    }

    [Fact]
    public void AllowReturnsANewPolicy()
    {
        var policy = TelemetryPolicy.Default.Allow("feature_used", TelemetryProperty.OneOf("feature", "export"));
        Assert.Empty(TelemetryPolicy.Default.AppEvents);
        Assert.Equal(new[] { "feature_used" }, policy.AppEvents);
    }

    [Fact]
    public void CleaningKeepsOnlyAllowedKeysAndValues()
    {
        var policy = TelemetryPolicy.Default.Allow("feature_used", TelemetryProperty.OneOf("feature", "export", "preview"),
            TelemetryProperty.Numeric("duration_ms"));
        var clean = policy.Clean("feature_used", new Dictionary<string, TelemetryValue>
        {
            ["feature"] = "C:\\Users\\someone\\invoice.pdf",
            ["duration_ms"] = double.NaN,
            ["reason"] = "export",
        })!;
        Assert.Empty(clean);
        clean = policy.Clean("feature_used", new Dictionary<string, TelemetryValue> { ["feature"] = "export", ["duration_ms"] = 120 })!;
        Assert.Equal(TelemetryValue.From("export"), clean["feature"]);
        Assert.Equal(TelemetryValue.From(120), clean["duration_ms"]);
        Assert.Null(policy.Clean("other_event", null));
    }
}
