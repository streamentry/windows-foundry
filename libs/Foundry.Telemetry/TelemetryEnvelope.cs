using System.Buffers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Foundry.Telemetry;

/// <summary>
/// The factory ingest envelope (telemetry repo, docs/FACTORY.md "Wire format"): AES-256-GCM over the UTF-8 batch JSON,
/// additional data <c>telemetry:v1:&lt;kid&gt;:POST:/v1/ingest</c>, sent as
/// <c>{"v":1,"kid":…,"nonce":…,"ciphertext":…}</c> with unpadded base64url fields and the 16-byte tag after the ciphertext.
/// </summary>
public static class TelemetryEnvelope
{
    public const string IngestPath = "/v1/ingest";
    public const int KeyBytes = 32;
    public const int NonceBytes = 12;
    public const int TagBytes = 16;
    /// <summary>The service rejects larger cleartext.</summary>
    public const int MaxClearBytes = 16384;

    public static bool IsSupported => AesGcm.IsSupported;

    public static byte[] AdditionalData(string kid) => Encoding.UTF8.GetBytes("telemetry:v1:" + kid + ":POST:" + IngestPath);

    /// <summary>1 to 32 characters of A-Z, a-z, 0-9, '-' and '_'.</summary>
    public static bool IsKeyId(string? kid) =>
        kid is { Length: >= 1 and <= 32 } && kid.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    /// <summary>Encrypts <paramref name="clear"/> and returns the outer JSON body. The nonce must be fresh random bytes.</summary>
    public static byte[] Seal(ReadOnlySpan<byte> clear, ReadOnlySpan<byte> key, string kid, ReadOnlySpan<byte> nonce)
    {
        if (clear.Length > MaxClearBytes) throw new ArgumentException("Cleartext is larger than 16 KiB.", nameof(clear));
        if (key.Length != KeyBytes) throw new ArgumentException("The key must be 32 bytes.", nameof(key));
        if (nonce.Length != NonceBytes) throw new ArgumentException("The nonce must be 12 bytes.", nameof(nonce));
        if (!IsKeyId(kid)) throw new ArgumentException("Invalid key id.", nameof(kid));
        var sealedBytes = new byte[clear.Length + TagBytes];
        using (var aes = new AesGcm(key, TagBytes))
            aes.Encrypt(nonce, clear, sealedBytes.AsSpan(0, clear.Length), sealedBytes.AsSpan(clear.Length), AdditionalData(kid));
        var buffer = new ArrayBufferWriter<byte>(sealedBytes.Length * 4 / 3 + 96);
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteNumber("v", 1);
            json.WriteString("kid", kid);
            json.WriteString("nonce", Base64Url.Encode(nonce));
            json.WriteString("ciphertext", Base64Url.Encode(sealedBytes));
            json.WriteEndObject();
        }
        return buffer.WrittenSpan.ToArray();
    }
}

internal static class Base64Url
{
    public static string Encode(ReadOnlySpan<byte> value) =>
        Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>The bytes of an unpadded base64url string, or null when it is anything else.</summary>
    public static byte[]? Decode(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length % 4 == 1) return null;
        if (!value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_')) return null;
        var text = value.Replace('-', '+').Replace('_', '/');
        text = text.PadRight(text.Length + (4 - text.Length % 4) % 4, '=');
        try { return Convert.FromBase64String(text); }
        catch (FormatException) { return null; }
    }
}
