using System.Collections.Frozen;

namespace Foundry.Telemetry;

/// <summary>
/// A property an app event may carry. <see cref="Numeric"/> keys take finite numbers; <see cref="OneOf"/> keys take
/// only the listed identifiers, so a property can never carry free text, a path or anything the user typed.
/// </summary>
public sealed class TelemetryProperty
{
    private TelemetryProperty(string key, IReadOnlySet<string>? values)
    {
        if (!TelemetryPolicy.ServerPropertyKeys.Contains(key))
            throw new ArgumentException($"'{key}' is not a property key the telemetry service accepts.", nameof(key));
        if (values is not null && (values.Count == 0 || values.Any(v => !TelemetryPolicy.IsIdentifier(v))))
            throw new ArgumentException($"'{key}' needs at least one value, each a 1-64 character identifier.", nameof(values));
        Key = key;
        Values = values;
    }

    public string Key { get; }
    /// <summary>Allowed values, or null for a numeric property.</summary>
    public IReadOnlySet<string>? Values { get; }

    public static TelemetryProperty Numeric(string key) => new(key, null);
    public static TelemetryProperty OneOf(string key, params string[] values) => new(key, values.ToFrozenSet(StringComparer.Ordinal));
}

/// <summary>
/// The allowlist of event names and property values. Lifecycle events are built in and only the client emits them;
/// an app adds coarse events with <see cref="Allow"/>, which returns a new policy (instances never change).
/// </summary>
public sealed class TelemetryPolicy
{
    public const string FirstOpen = "first_open";
    public const string SessionStart = "session_start";
    public const string SessionEnd = "session_end";
    public const string ActiveDay = "active_day";
    public const string QueueLoss = "telemetry_queue_loss";
    public const int MaxProperties = 8;
    public const double MaxMagnitude = 1e12;

    /// <summary>Property keys the factory service keeps (telemetry repo, src/factory.ts); anything else it drops.</summary>
    internal static readonly FrozenSet<string> ServerPropertyKeys = new[]
    {
        "feature", "level", "duration_seconds", "duration_ms", "error_code", "currency", "amount_minor", "amount_micros",
        "precision", "source", "placement", "achievement", "result", "reason", "step", "dropped_count",
    }.ToFrozenSet(StringComparer.Ordinal);

    public static readonly IReadOnlySet<string> LifecycleEvents =
        new[] { FirstOpen, SessionStart, SessionEnd, ActiveDay, QueueLoss }.ToFrozenSet(StringComparer.Ordinal);

    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, TelemetryProperty>> Lifecycle =
        new Dictionary<string, IReadOnlyDictionary<string, TelemetryProperty>>(StringComparer.Ordinal)
        {
            [FirstOpen] = Rules(),
            [SessionStart] = Rules(),
            [SessionEnd] = Rules(TelemetryProperty.Numeric("duration_seconds")),
            [ActiveDay] = Rules(),
            [QueueLoss] = Rules(TelemetryProperty.Numeric("dropped_count")),
        };

    private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, TelemetryProperty>> appEvents;

    private TelemetryPolicy(IReadOnlyDictionary<string, IReadOnlyDictionary<string, TelemetryProperty>> appEvents) => this.appEvents = appEvents;

    /// <summary>Lifecycle events only. This is what every Foundry app sends unless it allows more.</summary>
    public static TelemetryPolicy Default { get; } = new(new Dictionary<string, IReadOnlyDictionary<string, TelemetryProperty>>());

    public IEnumerable<string> AppEvents => appEvents.Keys;

    /// <summary>Returns a policy that also accepts <paramref name="name"/> with exactly these properties.</summary>
    public TelemetryPolicy Allow(string name, params TelemetryProperty[] properties)
    {
        if (!IsIdentifier(name)) throw new ArgumentException("Event names are 1-64 character identifiers.", nameof(name));
        if (LifecycleEvents.Contains(name)) throw new ArgumentException($"'{name}' is a lifecycle event and is sent by the client.", nameof(name));
        if (properties.Length > MaxProperties) throw new ArgumentException("At most 8 properties per event.", nameof(properties));
        var next = new Dictionary<string, IReadOnlyDictionary<string, TelemetryProperty>>(appEvents, StringComparer.Ordinal)
        {
            [name] = Rules(properties),
        };
        return new TelemetryPolicy(next);
    }

    internal bool IsAppEvent(string name) => appEvents.ContainsKey(name);

    /// <summary>
    /// The allowed subset of <paramref name="props"/> for event <paramref name="name"/>, or null when the event is not
    /// allowed. Unknown keys, values outside the enumerated set and non-finite numbers are dropped.
    /// </summary>
    internal Dictionary<string, TelemetryValue>? Clean(string name, IEnumerable<KeyValuePair<string, TelemetryValue>>? props)
    {
        if (!IsIdentifier(name)) return null;
        if (!appEvents.TryGetValue(name, out var rules) && !Lifecycle.TryGetValue(name, out rules)) return null;
        var clean = new Dictionary<string, TelemetryValue>(StringComparer.Ordinal);
        foreach (var (key, value) in props ?? [])
        {
            if (clean.Count >= MaxProperties) break;
            if (!rules.TryGetValue(key, out var rule) || clean.ContainsKey(key)) continue;
            if (rule.Values is null ? IsSafeNumber(value) : value.Text is { } text && rule.Values.Contains(text))
                clean[key] = value;
        }
        return clean;
    }

    /// <summary>The service's identifier rule: [A-Za-z0-9][A-Za-z0-9_.-]{0,63}.</summary>
    public static bool IsIdentifier(string? value) =>
        value is { Length: >= 1 and <= 64 } && char.IsAsciiLetterOrDigit(value[0]) &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '.' or '-');

    internal static bool IsSafeNumber(TelemetryValue value) =>
        value.Number is { } n && double.IsFinite(n) && Math.Abs(n) <= MaxMagnitude;

    /// <summary>A stored value the service would accept: an identifier, a bounded finite number or a boolean.</summary>
    internal static bool IsSafeValue(TelemetryValue value) => value.Kind switch
    {
        TelemetryValueKind.Text => IsIdentifier(value.Text),
        TelemetryValueKind.Boolean => true,
        _ => IsSafeNumber(value),
    };

    private static IReadOnlyDictionary<string, TelemetryProperty> Rules(params TelemetryProperty[] properties)
    {
        var rules = new Dictionary<string, TelemetryProperty>(StringComparer.Ordinal);
        foreach (var p in properties)
            if (!rules.TryAdd(p.Key, p)) throw new ArgumentException($"Duplicate property '{p.Key}'.", nameof(properties));
        return rules;
    }
}
