using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using Foundry.Storage;

namespace Foundry.Telemetry;

/// <summary>
/// Builds the telemetry client for a Foundry app from its build configuration.
///
/// Release CI sets the MSBuild properties FoundryTelemetryEndpoint, FoundryTelemetryKey, FoundryTelemetryKid,
/// FoundryTelemetryEnvironment and FoundryTelemetryDistribution, which Directory.Build.targets turns into
/// <see cref="AssemblyMetadataAttribute"/> entries on the app's own assembly. A build without them gets a client
/// that stores and sends nothing. Data lives in LocalAppData/WindowsFoundry/&lt;slug&gt;/telemetry/&lt;environment&gt;.
/// </summary>
public static class FoundryTelemetry
{
    public const string EndpointKey = "FoundryTelemetryEndpoint";
    public const string KeyKey = "FoundryTelemetryKey";
    public const string KeyIdKey = "FoundryTelemetryKid";
    public const string EnvironmentKey = "FoundryTelemetryEnvironment";
    public const string DistributionKey = "FoundryTelemetryDistribution";

    /// <param name="appId">The lowercase appId from app.foundry.json, for example windowsfoundry.referencecounter.</param>
    /// <param name="slug">The app folder name, which names its local data folder.</param>
    /// <param name="appAssembly">The app's entry assembly, which carries the build metadata.</param>
    public static TelemetryClient Create(string appId, string slug, Assembly appAssembly, TelemetryPolicy? policy = null)
    {
        try
        {
            var options = OptionsFrom(Metadata(appAssembly), appId, Describe(appAssembly));
            if (options is null) return TelemetryClient.Unconfigured();
            var folder = Path.Combine(AppPaths.Local(slug), "telemetry", options.Environment);
            return new TelemetryClient(options, new FileTelemetryStorage(folder), new HttpTelemetryTransport(), policy: policy);
        }
        catch (Exception)
        {
            return TelemetryClient.Unconfigured();
        }
    }

    /// <summary>Options from build metadata, or null when the build has no (valid) telemetry configuration.</summary>
    internal static TelemetryOptions? OptionsFrom(IReadOnlyDictionary<string, string> metadata, string appId, TelemetryMetadata device)
    {
        string? Get(string key) => metadata.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : null;
        var endpoint = Get(EndpointKey);
        var key = Get(KeyKey);
        if (endpoint is null || key is null) return null;
        return TelemetryOptions.Create(endpoint, key, Get(KeyIdKey), appId, Get(EnvironmentKey) ?? "development",
            device with { Distribution = Get(DistributionKey) ?? "direct" });
    }

    internal static IReadOnlyDictionary<string, string> Metadata(Assembly assembly)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var a in assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
            if (a.Key.StartsWith("FoundryTelemetry", StringComparison.Ordinal) && a.Value is not null)
                result[a.Key] = a.Value;
        return result;
    }

    /// <summary>App version, Windows version, CPU architecture and UI language. Nothing that identifies a person.</summary>
    internal static TelemetryMetadata Describe(Assembly assembly)
    {
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        var version = informational?.Split('+')[0] ?? assembly.GetName().Version?.ToString();
        return new TelemetryMetadata
        {
            Version = version,
            Os = Environment.OSVersion.Version.ToString(),
            Device = "desktop",
            Locale = CultureInfo.CurrentUICulture.Name,
            Arch = RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant(),
        };
    }
}
