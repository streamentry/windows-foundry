using System.Text;
using System.Text.RegularExpressions;

namespace FileOrganizer.Core;

/// <summary>
/// Sender details printed on an invoice that identify who sent it: email addresses, website domains, tax/VAT IDs and IBANs.
/// Rows in a "Bill to" / "Ship to" / "Customer" block (the buyer's own details) are left out.
/// </summary>
public static partial class SenderKeys
{
    public static IReadOnlyList<string> From(IReadOnlyList<TextRow> rows)
    {
        var keys = new SortedSet<string>(StringComparer.Ordinal);
        int buyerUntil = -1, buyerPage = -1;
        foreach (var row in rows)
        {
            bool inBuyerBlock = row.Page == buyerPage && row.Row <= buyerUntil;
            if (!inBuyerBlock && BuyerLabel().IsMatch(row.Text)) { buyerPage = row.Page; buyerUntil = row.Row + 3; inBuyerBlock = true; }
            if (inBuyerBlock) continue; // the label row and the three rows after it
            foreach (Match m in Email().Matches(row.Text)) keys.Add("email:" + m.Value.ToLowerInvariant());
            foreach (Match m in Web().Matches(row.Text)) keys.Add("web:" + m.Groups["d"].Value.ToLowerInvariant());
            foreach (Match m in TaxId().Matches(row.Text)) { string v = Compact(m.Groups["v"].Value); if (v.Any(char.IsDigit) && v.Length >= 6) keys.Add("tax:" + v); }
            foreach (Match m in Iban().Matches(row.Text)) keys.Add("iban:" + Compact(m.Value));
        }
        return keys.ToArray();
    }

    private static string Compact(string value) => new(value.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    // A label at the start of a row: "Bill to", "Ship to" ... or "Customer:", "Client:", "Recipient:" (a colon is required for
    // these, so "Customer Example Inc" or "accounts@customer.example" do not start a block).
    [GeneratedRegex(@"^\s*(?:(?:bill(?:ed)?|ship|sold|invoice|deliver(?:y)?)\s*to\b|(?:customer|client|recipient)\s*:)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BuyerLabel();
    [GeneratedRegex(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9\-]+(?:\.[A-Za-z0-9\-]+)*\.[A-Za-z]{2,}", RegexOptions.CultureInvariant)]
    private static partial Regex Email();
    [GeneratedRegex(@"(?:https?://|\bwww\.)(?:www\.)?(?<d>[A-Za-z0-9\-]+(?:\.[A-Za-z0-9\-]+)*\.[A-Za-z]{2,})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Web();
    [GeneratedRegex(@"\b(?:VAT|Tax\s*ID|TIN|ABN|EIN|GST|USt-?IdNr|UID)\b\s*(?:No\.?|Number|#|Reg\.?\s*No\.?)?\s*[:.]?\s*(?<v>[A-Z]{0,2}\s?[0-9][0-9A-Z \-]{4,20}[0-9A-Z])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TaxId();
    [GeneratedRegex(@"\b[A-Z]{2}[0-9]{2}(?:\s?[A-Z0-9]{4}){2,7}(?:\s?[A-Z0-9]{1,4})?\b", RegexOptions.CultureInvariant)]
    private static partial Regex Iban();
}

/// <summary>
/// Remembers which supplier the user confirmed for which sender details, so the next invoice from the same sender can be
/// pre-filled. Only confirmations teach it. A supplier is suggested only when every sender key on the new document is
/// known and all point to the same supplier; a key ever confirmed with two different suppliers (for example the buyer's
/// own VAT number, or a shared email provider address) is marked shared and never used again. A suggestion is still only a
/// pre-fill the user confirms. Stored locally as tab-separated text; nothing is uploaded.
/// </summary>
public sealed class SupplierMemory
{
    public const int MaxKeys = 5000;
    private const string Shared = "";
    private readonly Dictionary<string, string> suppliers = new(StringComparer.Ordinal);

    public int Count => suppliers.Count;

    public sealed record Suggestion(string Supplier, IReadOnlyList<string> Keys);

    public Suggestion? Suggest(IReadOnlyList<string> keys)
    {
        var usable = keys.Where(k => !(suppliers.TryGetValue(k, out var s) && s == Shared)).ToArray();
        if (usable.Length == 0 || usable.Any(k => !suppliers.ContainsKey(k))) return null;
        var names = usable.Select(k => suppliers[k]).Distinct(StringComparer.Ordinal).ToArray();
        return names.Length == 1 ? new(names[0], usable) : null;
    }

    /// <summary>Learns a confirmed supplier. Returns false when nothing could be learned (no keys, or the memory is full).</summary>
    public bool Learn(IReadOnlyList<string> keys, string supplier)
    {
        string name = Clean(supplier);
        if (name.Length == 0 || keys.Count == 0) return false;
        bool learned = false;
        foreach (string key in keys)
        {
            if (key.Length == 0 || key.Any(char.IsControl)) continue;
            if (!suppliers.TryGetValue(key, out var known))
            {
                if (suppliers.Count >= MaxKeys) continue;
                suppliers[key] = name; learned = true;
            }
            else if (known != Shared && !string.Equals(known, name, StringComparison.Ordinal)) { suppliers[key] = Shared; learned = true; }
        }
        return learned;
    }

    private static string Clean(string value) => new string(value.Trim().Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();

    public static SupplierMemory Load(string path)
    {
        var memory = new SupplierMemory();
        if (!File.Exists(path)) return memory;
        foreach (string line in File.ReadLines(path, Encoding.UTF8))
        {
            int tab = line.IndexOf('\t');
            if (tab <= 0 || memory.suppliers.Count >= MaxKeys) continue;
            memory.suppliers[line[..tab]] = line[(tab + 1)..];
        }
        return memory;
    }

    /// <summary>Writes the memory through a temporary file, so a crash never leaves it half written.</summary>
    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temp = path + ".tmp";
        File.WriteAllLines(temp, suppliers.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "\t" + p.Value), new UTF8Encoding(false));
        File.Move(temp, path, overwrite: true);
    }
}
