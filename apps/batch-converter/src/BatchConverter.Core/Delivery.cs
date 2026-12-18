using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace BatchConverter.Core;

/// <summary>One manifest row. Result is PASS, FAIL, INFEASIBLE or SKIPPED; only PASS has an output file.</summary>
public sealed record DeliveryRow(int Index, string SourceFile, string? SourceSha256, string Result, string? OutputFile = null,
    string? OutputSha256 = null, int Width = 0, int Height = 0, long Bytes = 0, double? Quality = null, IReadOnlyList<string>? Reasons = null,
    int ContentWidth = 0, int ContentHeight = 0)
{
    public static DeliveryRow Failed(int index, string source, string? sha, string result, params string[] reasons) =>
        new(index, source, sha, result, Reasons: reasons);
}

public static partial class DeliveryNames
{
    [GeneratedRegex(@"\{(name|index(?::0{1,6})?)\}")]
    private static partial Regex Token();

    public static void ValidatePattern(string pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern) || pattern.Length > 100) throw new ArgumentException("Name pattern must be 1–100 characters.");
        string rest = Token().Replace(pattern, "");
        if (rest.Contains('{') || rest.Contains('}')) throw new ArgumentException("Name pattern supports only {name}, {index} and {index:000}.");
        if (!Token().IsMatch(pattern)) throw new ArgumentException("Name pattern must contain {name} or {index} so files do not collide.");
    }

    /// <summary>Builds a safe .jpg file name. Collisions are detected by the caller, which never overwrites.</summary>
    public static string Resolve(string pattern, string sourcePath, int index)
    {
        ValidatePattern(pattern);
        string stem = Path.GetFileNameWithoutExtension(sourcePath);
        string name = Token().Replace(pattern, m => m.Value == "{name}" ? stem
            : m.Value == "{index}" ? index.ToString(CultureInfo.InvariantCulture)
            : index.ToString(new string('0', m.Value.Length - "{index:}".Length), CultureInfo.InvariantCulture));
        var sb = new StringBuilder(name.Length);
        var invalid = Path.GetInvalidFileNameChars();
        foreach (char c in name) sb.Append(char.IsControl(c) || invalid.Contains(c) || c is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*' ? '_' : c);
        string safe = sb.ToString().Trim().TrimEnd('.');
        if (safe.Length > 120) safe = safe[..120];
        if (safe.Length == 0) safe = "image-" + index.ToString(CultureInfo.InvariantCulture);
        string device = safe.Split('.')[0].ToUpperInvariant();
        if (device is "CON" or "PRN" or "AUX" or "NUL" || (device.Length == 4 && (device.StartsWith("COM", StringComparison.Ordinal) || device.StartsWith("LPT", StringComparison.Ordinal)) && char.IsAsciiDigit(device[3])))
            safe = "_" + safe;
        return safe + ".jpg";
    }
}

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, UseStringEnumConverter = true)]
[JsonSerializable(typeof(DeliveryContract))]
internal sealed partial class ContractJson : JsonSerializerContext;

public static class ContractFile
{
    public static string Serialize(DeliveryContract contract)
    {
        contract.Validate();
        return JsonSerializer.Serialize(contract, ContractJson.Default.DeliveryContract);
    }

    /// <summary>Parses a contract; unknown properties are rejected so a typo cannot silently drop a rule.</summary>
    public static DeliveryContract Parse(string json)
    {
        if (json.Length > 64_000) throw new ArgumentException("Contract file is too large.");
        DeliveryContract? contract;
        try { contract = JsonSerializer.Deserialize(json, ContractJson.Default.DeliveryContract); }
        catch (JsonException ex) { throw new ArgumentException("Contract file is not valid: " + ex.Message, ex); }
        if (contract is null) throw new ArgumentException("Contract file is empty.");
        contract.Validate();
        return contract;
    }

    public static DeliveryContract Load(string path) =>
        new FileInfo(path) is { Exists: true, Length: <= 64_000 } ? Parse(File.ReadAllText(path)) : throw new ArgumentException("Contract file not found or too large.");

    public static void Save(string path, DeliveryContract contract)
    {
        string json = Serialize(contract);
        string temp = path + ".tmp-" + Guid.NewGuid().ToString("N");
        File.WriteAllText(temp, json);
        File.Move(temp, path, overwrite: true);
    }
}

public static class DeliveryManifest
{
    public const string FileName = "delivery-manifest.csv";
    public const string ContractFileName = "delivery-contract.json";

    /// <summary>Writes the manifest and the exact contract used next to the outputs. Never overwrites.</summary>
    public static void Write(string outputFolder, DeliveryContract contract, IEnumerable<DeliveryRow> rows)
    {
        var sb = new StringBuilder();
        Row(sb, ["index", "source_file", "source_sha256", "result", "output_file", "output_sha256", "width", "height", "content_width", "content_height", "bytes", "jpeg_quality", "notes"]);
        foreach (var r in rows)
            Row(sb, [r.Index.ToString(CultureInfo.InvariantCulture), r.SourceFile, r.SourceSha256 ?? "", r.Result, r.OutputFile ?? "", r.OutputSha256 ?? "",
                r.Result == "PASS" ? r.Width.ToString(CultureInfo.InvariantCulture) : "", r.Result == "PASS" ? r.Height.ToString(CultureInfo.InvariantCulture) : "",
                r.Result == "PASS" ? r.ContentWidth.ToString(CultureInfo.InvariantCulture) : "", r.Result == "PASS" ? r.ContentHeight.ToString(CultureInfo.InvariantCulture) : "",
                r.Result == "PASS" ? r.Bytes.ToString(CultureInfo.InvariantCulture) : "", r.Quality?.ToString("0.000", CultureInfo.InvariantCulture) ?? "",
                string.Join(" | ", r.Reasons ?? [])]);
        WriteNew(Path.Combine(outputFolder, FileName), sb.ToString());
        WriteNew(Path.Combine(outputFolder, ContractFileName), ContractFile.Serialize(contract));
    }

    private static void WriteNew(string path, string text)
    {
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var writer = new StreamWriter(stream, new UTF8Encoding(true));
        writer.Write(text);
    }

    private static void Row(StringBuilder sb, string[] values)
    {
        sb.AppendJoin(',', values.Select(Cell));
        sb.Append("\r\n");
    }

    private static string Cell(string value)
    {
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r') value = "'" + value;
        return value.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
    }
}
