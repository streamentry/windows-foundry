using System.Globalization;
using System.Text.RegularExpressions;

namespace FileOrganizer.Core;

/// <summary>One visual row of document text, as produced by PDF/scan OCR, with 1-based page and row numbers.</summary>
public sealed record TextRow(int Page, int Row, string Text);

public enum DateConvention { Unknown, DayFirst, MonthFirst }

/// <summary>
/// Extracts invoice fields from unlabeled-format document text (PDF or scan OCR) by recognised labels only.
/// Precision first: a value is proposed only when exactly one distinct, unambiguous value is found for the field.
/// Ambiguous numeric dates (03/04/2026), ambiguous amounts (1,234), bare "$" or "¥", conflicting totals,
/// negative totals and unlabeled suppliers are routed to review instead of being guessed.
/// </summary>
public static partial class InvoiceTextExtractor
{
    private static readonly string[] Months = ["january", "february", "march", "april", "may", "june", "july", "august", "september", "october", "november", "december"];

    // ISO 4217 codes accepted as explicit currency evidence. Other three-letter words (VAT, INV, QTY) are ignored.
    private static readonly HashSet<string> Codes = new(StringComparer.Ordinal)
    { "USD", "EUR", "GBP", "CHF", "CAD", "AUD", "NZD", "JPY", "CNY", "HKD", "SGD", "SEK", "NOK", "DKK", "PLN", "CZK", "HUF", "INR", "MXN", "BRL", "ZAR", "AED", "VND", "THB", "KRW", "IDR", "MYR", "PHP", "TRY", "ILS", "RON", "BHD", "IQD", "JOD", "KWD", "LYD", "OMR", "TND", "SAR", "QAR", "EGP", "NGN", "KES", "CLP", "COP", "ARS", "PEN" };

    // Label alternatives. Order matters inside each alternation (longest first).
    // OCR often drops "#:" ("Invoice #: INV-1" -> "Invoice INV-1"), so a bare "Invoice" followed by an ID-like token with a digit counts.
    [GeneratedRegex(@"(?<id>\binvoice\s*(?:number|no\.?|num\.?|id|\#)|\binv\.?\s*(?:no\.?|\#)|\binvoice(?=\s*:)|\binvoice(?=\s+[A-Za-z0-9\-/_.]*\d[A-Za-z0-9\-/_.]*(?:\s|$)))" +
                    @"|(?<excl>\b(?:due|payment\s*due|order|delivery|ship(?:ping)?|service|paid|expiry|expiration)\s*date\b|\bdate\s*(?:due|paid|of\s*delivery)\b)" +
                    @"|(?<date>\binvoice\s*date\b|\bdate\s*of\s*issue\b|\bissue\s*date\b|\bdate\s*issued\b|\bdated\b|\bdate\b)" +
                    @"|(?<sub>\bsub[\s\-]?total\b|\bnet\s*total\b|\btotal\s*(?:excl\.?|excluding|net|before\s*tax)\b)" +
                    @"|(?<tax>(?:\btotal\s*(?:vat|tax)\b|\b(?:vat|tax|gst)(?:\s*total)?\b)(?:\s*\(?\d{1,2}(?:[.,]\d{1,2})?\s*%\)?)?)" +
                    @"|(?<nottotal>\btotal\s*(?:hours|qty|quantity|items?)\b)" +
                    @"|(?<total>\b(?:total\s*(?:amount\s*)?due|amount\s*due|balance\s*due|grand\s*total|invoice\s*total|total\s*amount|amount\s*payable|total\s*payable|total(?:\s*\(incl\.?[^)]*\))?)\b)" +
                    @"|(?<currency>\bcurrency\b)" +
                    @"|(?<supplier>\b(?:supplier|vendor|seller|sold\s*by|billed\s*by|issued\s*by)\b)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Labels();

    // Strips label punctuation but never a minus sign in front of an amount (credit notes).
    [GeneratedRegex(@"^(?:[\s:#.]|[\-–](?!\s*[\d$€£¥(]))*")]
    private static partial Regex Separator();

    [GeneratedRegex(@"^(?<v>[A-Za-z0-9][A-Za-z0-9\-/_.]{0,39})")]
    private static partial Regex IdToken();

    [GeneratedRegex(@"^(?<y>\d{4})-(?<m>\d{1,2})-(?<d>\d{1,2})\b")]
    private static partial Regex IsoDate();

    [GeneratedRegex(@"^(?<a>\d{1,2})[./\-](?<b>\d{1,2})[./\-](?<y>\d{2,4})\b")]
    private static partial Regex NumericDate();

    [GeneratedRegex(@"^(?<d>\d{1,2})(?:st|nd|rd|th)?\s+(?<mon>[A-Za-z]{3,9})\.?,?\s+(?<y>\d{4})\b")]
    private static partial Regex DayMonthName();

    [GeneratedRegex(@"^(?<mon>[A-Za-z]{3,9})\.?\s+(?<d>\d{1,2})(?:st|nd|rd|th)?,?\s+(?<y>\d{4})\b")]
    private static partial Regex MonthNameDay();

    // Space/apostrophe grouping only as exact 3-digit groups, so a merged OCR row like "120.00 150" is not read as one number.
    [GeneratedRegex(@"^(?<pre>US\$|[A-Z]{3}(?=[\s\d])|[$€£¥])?\s*(?<neg>-|\()?\s*(?<num>\d{1,3}(?:[   ']\d{3})+(?:[.,]\d{1,2})?(?![\d.,])|\d[\d.,]*\d|\d)\)?\s*(?<post>[A-Z]{3}\b|[$€£¥])?")]
    private static partial Regex Amount();

    [GeneratedRegex(@"^(?:id|no\.?|number|num\.?|\#|vat|tax|code|ref)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SupplierNotName();

    private sealed record Hit(string Field, string Value, TextRow Row, string? Problem = null, string? AmountCurrency = null);

    /// <param name="fromOcr">Text came from OCR. Currency symbols are then not trusted on their own (measured: Windows OCR read £ as E or €).</param>
    public static InvoiceReview Extract(string file, IReadOnlyList<TextRow> rows, DateConvention convention = DateConvention.Unknown, bool fromOcr = false)
    {
        if (rows.Count > 20_000) throw new ArgumentException("Document text exceeds supported size.");
        var hits = new List<Hit>();
        string? bareDollarSeen = null;
        foreach (var row in rows)
        {
            // Measured: Courier OCR returned "A29—4947" and "2025—08—08" (em dash for hyphen); normalise dash look-alikes.
            string text = NormalizeDashes(row.Text.Length > 1000 ? row.Text[..1000] : row.Text);
            var matches = Labels().Matches(text);
            for (int i = 0; i < matches.Count; i++)
            {
                var m = matches[i];
                int end = i + 1 < matches.Count ? matches[i + 1].Index : text.Length;
                string value = text[(m.Index + m.Length)..end];
                value = value[Separator().Match(value).Length..].Trim();
                if (value.Length == 0) continue;
                string field = m.Groups["id"].Success ? "Invoice ID" : m.Groups["date"].Success ? "Date" : m.Groups["total"].Success ? "Total" :
                    m.Groups["currency"].Success ? "Currency" : m.Groups["supplier"].Success ? "Supplier" :
                    m.Groups["sub"].Success ? "Subtotal" : m.Groups["tax"].Success ? "Tax" : "";
                switch (field)
                {
                    case "Invoice ID":
                        var id = IdToken().Match(value);
                        if (id.Success && id.Value.Length >= 2 && id.Value.Any(char.IsAsciiDigit))
                        {
                            // A token that stops at an unexpected character was probably cut by OCR; never propose the fragment.
                            bool cut = id.Length < value.Length && !char.IsWhiteSpace(value[id.Length]) && value[id.Length] is not (',' or ';' or ')')
                            || SplitId().IsMatch(value[id.Length..]); // measured: Courier-Oblique OCR split "A16-7375" into "A1 6-7375"
                            hits.Add(new(field, id.Groups["v"].Value.TrimEnd('.', '-', '/'), row, cut ? $"Invoice ID: '{value.Split(' ')[0]}' may be cut or misread; confirm." : null));
                        }
                        break;
                    case "Date":
                        var (date, dateProblem) = ParseDate(value, convention);
                        if (date is not null || dateProblem is not null) hits.Add(new(field, date ?? value, row, dateProblem));
                        break;
                    case "Subtotal" or "Tax":
                        if (ParseAmount(value) is { Number: { } part, Problem: null }) hits.Add(new(field, part, row));
                        break;
                    case "Total":
                        var amount = ParseAmount(value);
                        if (amount is null) break;
                        hits.Add(new(field, amount.Value.Number ?? value, row, amount.Value.Problem, amount.Value.Currency));
                        if (amount.Value.Currency is { } cur)
                        {
                            if (fromOcr && amount.Value.FromSymbol && cur != "$" && cur != "¥")
                                hits.Add(new("Currency", cur, row, $"Currency: {cur} was read from a currency symbol by OCR, which can confuse £, € and E; confirm."));
                            else if (cur == "$") bareDollarSeen = value;
                            else if (cur == "¥") hits.Add(new("Currency", "¥", row, "Currency: ¥ is used for both JPY and CNY; confirm."));
                            else hits.Add(new("Currency", cur, row));
                        }
                        break;
                    case "Currency":
                        string code = value.Length >= 3 ? value[..3].ToUpperInvariant() : "";
                        if (Codes.Contains(code) && (value.Length == 3 || !char.IsAsciiLetter(value[3]))) hits.Add(new(field, code, row));
                        break;
                    case "Supplier":
                        string name = value.Length > 120 ? value[..120] : value;
                        if (name.Any(char.IsLetter) && !SupplierNotName().IsMatch(name)) hits.Add(new(field, name, row));
                        break;
                }
            }
        }

        // "1,234": thousands unless the currency may have three decimals (ISO 4217 minor units) or is unknown.
        var docCodes = hits.Where(h => h.Field == "Currency" && h.Problem is null).Select(h => h.Value).Distinct().ToList();
        hits = hits.Select(h =>
        {
            if (h.Problem != Ambiguous3) return h;
            // A symbol ($, ¥, €, £) or code on the amount itself decides; otherwise the document's single currency code.
            string? cur = h.AmountCurrency ?? (docCodes.Count == 1 ? docCodes[0] : null);
            bool grouping = cur is not null && !ThreeDecimalCurrencies.Contains(cur);
            return h with { Problem = grouping ? null : $"Total: '{h.Row.Text.Trim()}' could be a thousands group or a three-decimal amount; confirm the currency and amount." };
        }).ToList();

        // Measured: Courier OCR lost the minus sign of a credit note. A credit/refund document never gets an automatic total.
        if (rows.FirstOrDefault(r => CreditDocument().IsMatch(r.Text)) is { } credit)
            hits = hits.Select(h => h.Field == "Total" && h.Problem is null
                ? h with { Problem = $"Total: the document says '{CreditDocument().Match(credit.Text).Value}'; confirm the sign and amount." } : h).ToList();

        // Measured: at low resolution Windows OCR dropped ",81" from "EUR 461,81". Currencies with minor units print
        // decimals, so an OCR total without them is not trusted. Zero-decimal currencies (ISO 4217) and ¥ are exempt.
        if (fromOcr)
            hits = hits.Select(h =>
            {
                if (h.Field != "Total" || h.Problem is not null || HasDecimals().IsMatch(h.Row.Text)) return h;
                string? cur = h.AmountCurrency ?? (docCodes.Count == 1 ? docCodes[0] : null);
                return cur is "¥" || cur is not null && ZeroDecimalCurrencies.Contains(cur) ? h
                    : h with { Problem = $"Total: '{h.Row.Text.Trim()}' has no decimals as read by OCR, which can drop them; confirm." };
            }).ToList();

        // Measured: Helvetica-Oblique OCR read "£245.44" as "2245.44" in both passes. When the document states one
        // subtotal and one tax line, the total must equal their sum; otherwise it is not proposed.
        var subs = hits.Where(h => h.Field == "Subtotal").Select(h => h.Value).Distinct().ToList();
        var taxes = hits.Where(h => h.Field == "Tax").ToList();
        var totals = hits.Where(h => h.Field == "Total" && h.Problem is null).Select(h => h.Value).Distinct().ToList();
        if (subs.Count == 1 && taxes.Count == 1 && totals.Count == 1 &&
            decimal.TryParse(subs[0], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal sub) &&
            decimal.TryParse(taxes[0].Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal tax) &&
            decimal.TryParse(totals[0], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal sum) && sub + tax != sum)
            hits = hits.Select(h => h.Field == "Total" && h.Problem is null
                ? h with { Problem = $"Total: subtotal {subs[0]} + tax {taxes[0].Value} = {(sub + tax).ToString("0.00", CultureInfo.InvariantCulture)}, not {totals[0]}; confirm." } : h).ToList();
        hits = hits.Where(h => h.Field is not ("Subtotal" or "Tax")).ToList();

        var evidence = new List<FieldEvidence>();
        var problems = new List<string>();
        bool currencyFromDollar = false;
        if (!hits.Any(h => h.Field == "Currency") && bareDollarSeen is not null)
        {
            problems.Add("Currency: '$' alone is used by USD, CAD, AUD and others; confirm.");
            currencyFromDollar = true;
        }
        foreach (string field in new[] { "Supplier", "Invoice ID", "Date", "Currency", "Total" })
        {
            var found = hits.Where(h => h.Field == field).ToList();
            foreach (var h in found) evidence.Add(new(field, h.Value, h.Row.Row, h.Row.Page, h.Row.Text));
            var bad = found.Where(h => h.Problem is not null).Select(h => h.Problem!).Distinct().ToList();
            var values = found.Where(h => h.Problem is null).Select(h => h.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (bad.Count > 0) problems.AddRange(bad);
            else if (values.Count > 1) problems.Add($"{field}: {values.Count} different values ({string.Join(", ", values)}); confirm which applies.");
            else if (values.Count == 0 && !(field == "Currency" && currencyFromDollar))
                problems.Add(field == "Supplier" ? "Supplier: not labeled in the document; enter it during review." : $"{field}: not found with a recognised label.");
            // Measured on the GitHub Windows Server runner's OCR build: "A81-3813" read as "ABI-3813" and "Litware Consulting"
            // as "Li tware Consul ting", identically in both passes. Dates, totals and currencies can be validated from their
            // structure (calendar, decimals, subtotal + tax, ISO list); IDs and names cannot, so from OCR they are only candidates.
            else if (fromOcr && field is "Supplier" or "Invoice ID")
                problems.Add($"{field}: '{values[0]}' was read by OCR and cannot be checked from its structure; confirm.");
        }
        // Only a single, problem-free value is proposed; everything else stays evidence for review.
        var proposed = evidence.Where(e => !problems.Any(p => p.StartsWith(e.Field + ":", StringComparison.Ordinal))).ToList();
        var unresolved = evidence.Except(proposed).Select(e => e with { Field = e.Field + " (candidate)" });
        return new(file, proposed.Concat(unresolved).ToArray(), problems.AsReadOnly()) { SenderKeys = Core.SenderKeys.From(rows) };
    }

    /// <summary>
    /// Merges two independent OCR passes of the same document: a field is proposed only when both passes propose the
    /// identical value. Disagreement, or a value read by only one pass, becomes a review reason with both readings.
    /// </summary>
    public static InvoiceReview Agree(InvoiceReview first, InvoiceReview second)
    {
        var evidence = new List<FieldEvidence>();
        var problems = new List<string>();
        string[] fields = ["Supplier", "Invoice ID", "Date", "Currency", "Total"];
        foreach (string field in fields)
        {
            string? a = first.ValueOf(field), b = second.ValueOf(field);
            var own = first.Evidence.Where(e => e.Field == field || e.Field == field + " (candidate)").ToList();
            if (a is not null && string.Equals(a, b, StringComparison.Ordinal)) { evidence.AddRange(own); continue; }
            evidence.AddRange(own.Select(e => e with { Field = field + " (candidate)" }));
            if (a is not null || b is not null)
                problems.Add(a is not null && b is not null
                    ? $"{field}: two OCR passes read different values ({a} / {b}); confirm."
                    : $"{field}: only one of two OCR passes read a value ({a ?? b}); confirm.");
            else
            {
                var reasons = first.Problems.Where(p => p.StartsWith(field + ":", StringComparison.Ordinal)).ToList();
                problems.AddRange(reasons.Count > 0 ? reasons : second.Problems.Where(p => p.StartsWith(field + ":", StringComparison.Ordinal)));
            }
        }
        problems.AddRange(first.Problems.Concat(second.Problems).Where(p => !fields.Any(f => p.StartsWith(f + ":", StringComparison.Ordinal))).Distinct());
        // Sender keys count only when both passes read them identically (an OCR misread must not match a stored key).
        return new(first.File, evidence.AsReadOnly(), problems.Distinct().ToArray()) { SenderKeys = first.SenderKeys.Intersect(second.SenderKeys, StringComparer.Ordinal).ToArray() };
    }

    /// <summary>
    /// Turns every value of an OCR review into a pre-filled candidate that the user confirms; nothing read by OCR is
    /// accepted automatically. Measured reason: on a fresh held-out font (Courier-Bold 10) OCR dropped rows that the
    /// credit-note and conflicting-total rules depend on, and 5 of 59 agreed values were wrong (91.5%); the GitHub
    /// runner's OCR build misread IDs and names that this PC read correctly.
    /// </summary>
    public static InvoiceReview Prefill(InvoiceReview ocr)
    {
        var accepted = ocr.Evidence.Where(e => !e.Field.EndsWith(" (candidate)", StringComparison.Ordinal)).ToList();
        var problems = ocr.Problems.Concat(accepted.Select(e => e.Field).Distinct()
            .Select(f => $"{f}: '{ocr.ValueOf(f)}' pre-filled from OCR (both passes agree); confirm.")).ToArray();
        var evidence = ocr.Evidence.Select(e => accepted.Contains(e) ? e with { Field = e.Field + " (candidate)" } : e).ToArray();
        return new(ocr.File, evidence, problems) { SenderKeys = ocr.SenderKeys };
    }

    [GeneratedRegex(@"\bcredit\s*(?:note|memo)\b|\brefund\b|\bgutschrift\b|\bavoir\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CreditDocument();

    private static (string? Date, string? Problem) ParseDate(string value, DateConvention convention)
    {
        int y, mo, d;
        Match m;
        if ((m = IsoDate().Match(value)).Success) { y = int.Parse(m.Groups["y"].Value, CultureInfo.InvariantCulture); mo = int.Parse(m.Groups["m"].Value, CultureInfo.InvariantCulture); d = int.Parse(m.Groups["d"].Value, CultureInfo.InvariantCulture); }
        else if ((m = DayMonthName().Match(value)).Success || (m = MonthNameDay().Match(value)).Success)
        {
            mo = MonthOf(m.Groups["mon"].Value);
            if (mo == 0) return (null, null);
            y = int.Parse(m.Groups["y"].Value, CultureInfo.InvariantCulture); d = int.Parse(m.Groups["d"].Value, CultureInfo.InvariantCulture);
        }
        else if ((m = NumericDate().Match(value)).Success)
        {
            if (m.Groups["y"].Value.Length != 4) return (null, "Date: two-digit year; confirm the date.");
            int a = int.Parse(m.Groups["a"].Value, CultureInfo.InvariantCulture), b = int.Parse(m.Groups["b"].Value, CultureInfo.InvariantCulture);
            y = int.Parse(m.Groups["y"].Value, CultureInfo.InvariantCulture);
            if (a > 12 && b <= 12) (d, mo) = (a, b);
            else if (b > 12 && a <= 12) (mo, d) = (a, b);
            else if (a == b) (d, mo) = (a, b);
            else if (convention == DateConvention.DayFirst) (d, mo) = (a, b);
            else if (convention == DateConvention.MonthFirst) (mo, d) = (a, b);
            else return (null, $"Date: '{m.Value}' could be day-first or month-first; confirm or set the date convention.");
        }
        else return (null, null);
        if (y is < 1990 or > 2100 || mo is < 1 or > 12 || d < 1 || d > DateTime.DaysInMonth(y, mo))
            return (null, $"Date: '{m.Value}' is not a valid calendar date.");
        return (new DateOnly(y, mo, d).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), null);
    }

    private static int MonthOf(string name)
    {
        string n = name.ToLowerInvariant();
        for (int i = 0; i < Months.Length; i++)
            if (n == Months[i] || (n.Length >= 3 && Months[i].StartsWith(n, StringComparison.Ordinal) && (n.Length == 3 || n == "sept"))) return i + 1;
        return 0;
    }

    private static (string? Number, string? Currency, string? Problem, bool FromSymbol)? ParseAmount(string value)
    {
        var m = Amount().Match(value);
        if (!m.Success || !m.Groups["num"].Success) return null;
        // OCR splits numbers ("$1 ,040.83"); reading only the first part would be a confident wrong total.
        if (SplitNumber().IsMatch(value[(m.Groups["num"].Index + m.Groups["num"].Length)..]))
            return (null, null, $"Total: '{value.Trim()}' looks split by OCR; confirm the amount.", false);
        string pre = m.Groups["pre"].Value, post = m.Groups["post"].Value;
        if (pre.Length == 3 && pre != "US$" && !Codes.Contains(pre)) return null;
        // An explicit ISO code beats a shared symbol: "$1,234.56 USD" is USD.
        string? code = new[] { pre, post }.FirstOrDefault(Codes.Contains);
        string? currency = code ?? Symbol(pre) ?? Symbol(post);
        bool fromSymbol = code is null && currency is not null;
        if (m.Groups["neg"].Success) return (null, currency, "Total: negative amount (credit note?); confirm.", fromSymbol);
        string raw = m.Groups["num"].Value.Replace("'", "").Replace(" ", "").Replace(" ", "").Replace(" ", "");
        // Measured: Courier OCR read "£930.01" as "030.01". Amounts are not printed with leading zeros.
        if (raw.Length > 1 && raw[0] == '0' && char.IsAsciiDigit(raw[1]))
            return (null, currency, $"Total: '{value.Trim()}' has a leading zero, likely a misread currency symbol; confirm.", fromSymbol);
        string? number = NormalizeNumber(raw, out string? problem);
        if (number is null && ThreeDigitGroup(raw) is { } grouped) return (grouped, currency, Ambiguous3, fromSymbol);
        return (number, currency, problem is null ? null : $"Total: {problem}", fromSymbol);
    }

    private const string Ambiguous3 = "\u0000ambiguous-3";

    [GeneratedRegex(@"^\s+[\-\d]")]
    private static partial Regex SplitId();

    private static string NormalizeDashes(string s) => s.Replace('\u2014', '-').Replace('\u2013', '-').Replace('\u2010', '-').Replace('\u2011', '-').Replace('\u2212', '-');

    private static readonly HashSet<string> ZeroDecimalCurrencies = new(StringComparer.Ordinal) { "JPY", "KRW", "VND", "CLP", "ISK", "PYG", "UGX", "XAF", "XOF" };

    [GeneratedRegex(@"\d[.,]\d{1,2}(?!\d)")]
    private static partial Regex HasDecimals();

    [GeneratedRegex(@"^\)?\s*[.,]\s*\d|^\s+\d{1,3}(?:[.,]\d|\b)(?!\s*[A-Za-z]{2})")]
    private static partial Regex SplitNumber();

    // ISO 4217 currencies with three minor-unit digits, where "1,234" may be a decimal amount.
    private static readonly HashSet<string> ThreeDecimalCurrencies = new(StringComparer.Ordinal) { "BHD", "IQD", "JOD", "KWD", "LYD", "OMR", "TND" };

    /// <summary>"1,234" or "1.234": the value it has if the separator groups thousands. Null for any other shape.</summary>
    private static string? ThreeDigitGroup(string raw)
    {
        char sep = raw.Contains(',') ? ',' : '.';
        if (raw.Contains(',') && raw.Contains('.')) return null;
        if (raw.Count(c => c == sep) != 1 || !Grouped(raw, sep)) return null;
        return raw.Replace(sep.ToString(), "") + ".00";
    }

    private static string? Symbol(string s) => s switch
    {
        "€" => "EUR", "£" => "GBP", "US$" => "USD", "$" => "$", "¥" => "¥",
        _ when s.Length == 3 && Codes.Contains(s) => s,
        _ => null,
    };

    /// <summary>Normalises 1,234.56 / 1.234,56 / 1 234,56 / 1234.5 to invariant form. Returns null with a problem when ambiguous.</summary>
    public static string? NormalizeNumber(string raw, out string? problem)
    {
        problem = null;
        int lastDot = raw.LastIndexOf('.'), lastComma = raw.LastIndexOf(',');
        string integer, fraction = "";
        if (lastDot >= 0 && lastComma >= 0)
        {
            char dec = lastDot > lastComma ? '.' : ',', group = dec == '.' ? ',' : '.';
            int at = raw.LastIndexOf(dec);
            if (raw.IndexOf(dec) != at) { problem = $"'{raw}' has an unclear number format; confirm."; return null; }
            integer = raw[..at]; fraction = raw[(at + 1)..];
            if (!Grouped(integer, group)) { problem = $"'{raw}' has an unclear number format; confirm."; return null; }
            integer = integer.Replace(group.ToString(), "");
        }
        else if (lastDot >= 0 || lastComma >= 0)
        {
            char sep = lastDot >= 0 ? '.' : ',';
            int count = raw.Count(c => c == sep);
            string after = raw[(raw.LastIndexOf(sep) + 1)..];
            if (count > 1)
            {
                if (!Grouped(raw, sep)) { problem = $"'{raw}' has an unclear number format; confirm."; return null; }
                integer = raw.Replace(sep.ToString(), "");
            }
            else if (after.Length is 1 or 2) { integer = raw[..raw.IndexOf(sep)]; fraction = after; }
            else if (after.Length == 3) { problem = $"'{raw}' could mean {raw.Replace(sep.ToString(), "")} or {raw.Replace(sep, '.')}; confirm."; return null; }
            else { problem = $"'{raw}' has an unclear number format; confirm."; return null; }
        }
        else integer = raw;
        if (integer.Length == 0 || !integer.All(char.IsAsciiDigit) || !fraction.All(char.IsAsciiDigit) || integer.Length > 12)
        { problem = $"'{raw}' is not a supported amount; confirm."; return null; }
        string normalized = integer.TrimStart('0');
        if (normalized.Length == 0) normalized = "0";
        return fraction.Length == 0 ? normalized + ".00" : normalized + "." + fraction.PadRight(2, '0');
    }

    private static bool Grouped(string integerPart, char group)
    {
        var parts = integerPart.Split(group);
        return parts[0].Length is >= 1 and <= 3 && parts.Skip(1).All(p => p.Length == 3) && parts.All(p => p.All(char.IsAsciiDigit));
    }
}
