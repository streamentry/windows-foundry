using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Foundry.Telemetry;

public enum TelemetryValueKind { Text, Integer, Number, Boolean }

/// <summary>An event property value: an identifier-like string, a finite number or a boolean. Never free text.</summary>
[JsonConverter(typeof(TelemetryValueConverter))]
public readonly struct TelemetryValue : IEquatable<TelemetryValue>
{
    private readonly string? text;
    private readonly long integer;
    private readonly double number;

    private TelemetryValue(TelemetryValueKind kind, string? text, long integer, double number)
    {
        Kind = kind;
        this.text = text;
        this.integer = integer;
        this.number = number;
    }

    public TelemetryValueKind Kind { get; }
    public string? Text => Kind == TelemetryValueKind.Text ? text : null;
    public long? Integer => Kind == TelemetryValueKind.Integer ? integer : null;
    public double? Number => Kind switch { TelemetryValueKind.Number => number, TelemetryValueKind.Integer => integer, _ => null };
    public bool? Boolean => Kind == TelemetryValueKind.Boolean ? integer != 0 : null;

    public static TelemetryValue From(string value) => new(TelemetryValueKind.Text, value ?? "", 0, 0);
    public static TelemetryValue From(long value) => new(TelemetryValueKind.Integer, null, value, 0);
    public static TelemetryValue From(double value) => new(TelemetryValueKind.Number, null, 0, value);
    public static TelemetryValue From(bool value) => new(TelemetryValueKind.Boolean, null, value ? 1 : 0, 0);

    public static implicit operator TelemetryValue(string value) => From(value);
    public static implicit operator TelemetryValue(long value) => From(value);
    public static implicit operator TelemetryValue(int value) => From(value);
    public static implicit operator TelemetryValue(double value) => From(value);
    public static implicit operator TelemetryValue(bool value) => From(value);

    public bool Equals(TelemetryValue other) =>
        Kind == other.Kind && text == other.text && integer == other.integer && number.Equals(other.number);
    public override bool Equals(object? obj) => obj is TelemetryValue other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(Kind, text, integer, number);
    public static bool operator ==(TelemetryValue left, TelemetryValue right) => left.Equals(right);
    public static bool operator !=(TelemetryValue left, TelemetryValue right) => !left.Equals(right);

    public override string ToString() => Kind switch
    {
        TelemetryValueKind.Text => text ?? "",
        TelemetryValueKind.Integer => integer.ToString(CultureInfo.InvariantCulture),
        TelemetryValueKind.Number => number.ToString("R", CultureInfo.InvariantCulture),
        _ => integer != 0 ? "true" : "false",
    };
}

internal sealed class TelemetryValueConverter : JsonConverter<TelemetryValue>
{
    public override TelemetryValue Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.TokenType switch
    {
        JsonTokenType.String => TelemetryValue.From(reader.GetString() ?? ""),
        JsonTokenType.True => TelemetryValue.From(true),
        JsonTokenType.False => TelemetryValue.From(false),
        JsonTokenType.Number when reader.TryGetInt64(out var whole) => TelemetryValue.From(whole),
        JsonTokenType.Number => TelemetryValue.From(reader.GetDouble()),
        _ => throw new JsonException("Unsupported telemetry value."),
    };

    public override void Write(Utf8JsonWriter writer, TelemetryValue value, JsonSerializerOptions options)
    {
        switch (value.Kind)
        {
            case TelemetryValueKind.Text: writer.WriteStringValue(value.Text); break;
            case TelemetryValueKind.Integer: writer.WriteNumberValue(value.Integer!.Value); break;
            case TelemetryValueKind.Number: writer.WriteNumberValue(value.Number!.Value); break;
            default: writer.WriteBooleanValue(value.Boolean!.Value); break;
        }
    }
}

/// <summary>One queued event, exactly as it is persisted and sent.</summary>
internal sealed class TelemetryEvent
{
    [JsonPropertyName("id")] public string Id { get; init; } = "";
    [JsonPropertyName("install_id")] public string InstallId { get; init; } = "";
    [JsonPropertyName("session_id")] public string SessionId { get; init; } = "";
    [JsonPropertyName("name")] public string Name { get; init; } = "";
    [JsonPropertyName("occurred_at")] public long OccurredAt { get; init; }
    [JsonPropertyName("props")] public Dictionary<string, TelemetryValue> Props { get; init; } = [];
}

/// <summary>The cleartext batch. Metadata sits at the top level, which the service reads for every event in it.</summary>
internal sealed class IngestBatch
{
    [JsonPropertyName("app")] public string App { get; init; } = "";
    [JsonPropertyName("environment")] public string Environment { get; init; } = "";
    [JsonPropertyName("platform")] public string Platform { get; init; } = "";
    [JsonPropertyName("version")] public string? Version { get; init; }
    [JsonPropertyName("os")] public string? Os { get; init; }
    [JsonPropertyName("device")] public string? Device { get; init; }
    [JsonPropertyName("locale")] public string? Locale { get; init; }
    [JsonPropertyName("arch")] public string? Arch { get; init; }
    [JsonPropertyName("distribution")] public string? Distribution { get; init; }
    [JsonPropertyName("sdk_version")] public string? SdkVersion { get; init; }
    [JsonPropertyName("events")] public List<TelemetryEvent> Events { get; init; } = [];
}

internal sealed class IngestAck
{
    [JsonPropertyName("rejected")] public int? Rejected { get; init; }
}

[JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(IngestBatch))]
[JsonSerializable(typeof(List<TelemetryEvent>))]
[JsonSerializable(typeof(TelemetryEvent))]
[JsonSerializable(typeof(IngestAck))]
internal sealed partial class TelemetryJsonContext : JsonSerializerContext
{
}
