using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace FileOrganizer.Tests;

/// <summary>
/// Every shipped UI language must carry the same keys as en-US, the same {n} placeholders per key (a missing one throws
/// in string.Format at run time), no empty text and the right reading direction.
/// </summary>
public sealed partial class LocaleResourceTests
{
    private static readonly string Strings = FindStrings();

    private static string FindStrings()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "src", "FileOrganizer.App", "Strings");
            if (Directory.Exists(candidate)) return candidate;
        }
        throw new DirectoryNotFoundException("src/FileOrganizer.App/Strings not found above the test output folder.");
    }

    private static Dictionary<string, string> Load(string locale) =>
        XDocument.Load(Path.Combine(Strings, locale, "Resources.resw")).Root!.Elements("data")
            .ToDictionary(d => (string)d.Attribute("name")!, d => (string?)d.Element("value") ?? "");

    public static TheoryData<string> Locales()
    {
        var data = new TheoryData<string>();
        foreach (var dir in Directory.GetDirectories(Strings).Select(Path.GetFileName).Order(StringComparer.Ordinal))
            if (dir is not "en-US") data.Add(dir!);
        return data;
    }

    [GeneratedRegex(@"\{\d+(?:[:,][^}]*)?\}")]
    private static partial Regex Placeholder();

    private static string[] Placeholders(string s) => Placeholder().Matches(s).Select(m => m.Value).Distinct().Order(StringComparer.Ordinal).ToArray();

    [Fact]
    public void AtLeast31LanguagesIncludingEnglishAreBundled()
    {
        // AGENTS.md target. qps-ploc is the QA pseudo-locale and does not count.
        int languages = Directory.GetDirectories(Strings).Count(d => Path.GetFileName(d) != "qps-ploc");
        Assert.True(languages >= 31, $"{languages} languages");
    }

    [Theory]
    [MemberData(nameof(Locales))]
    public void MatchesEnglishKeysAndPlaceholders(string locale)
    {
        var en = Load("en-US");
        var t = Load(locale);
        Assert.Equal(en.Keys.Order(StringComparer.Ordinal), t.Keys.Order(StringComparer.Ordinal));
        foreach (var (key, value) in t)
        {
            Assert.False(string.IsNullOrWhiteSpace(value), $"{locale} {key} is empty");
            Assert.True(Placeholders(en[key]).SequenceEqual(Placeholders(value)), $"{locale} {key}: placeholders differ from en-US");
            _ = string.Format(System.Globalization.CultureInfo.InvariantCulture, value, Enumerable.Range(0, 9).Cast<object>().ToArray());
        }
    }

    [Theory]
    [MemberData(nameof(Locales))]
    public void ReadingDirectionMatchesTheScript(string locale)
    {
        string expected = locale.Split('-')[0] is "ar" or "he" or "fa" or "ur" ? "RightToLeft" : "LeftToRight";
        Assert.Equal(expected, Load(locale)["Root.FlowDirection"]);
    }
}
