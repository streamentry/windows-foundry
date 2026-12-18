using System.Text;
using DevProxy.Core;
using Xunit;

namespace DevProxy.Tests;

public class CapsuleTests
{
    private static IReadOnlyList<DriftChange> Drift(string a, string b) => ContractDrift.Compare(a, b);

    [Fact]
    public void ValueChangesPaginationAndKeyOrderAreNotDrift()
    {
        Assert.Empty(Drift("""{"items":[{"id":1,"name":"a"},{"id":2,"name":"b"}],"next":"p2"}""",
                           """{"next":"p9","items":[{"name":"z","id":7}]}"""));
    }

    [Fact]
    public void RemovedTypeChangedAndNullAreBreaking()
    {
        var c = Drift("""{"items":[{"id":1,"price":2.5,"sku":"x"}],"total":1}""", """{"items":[{"id":"1","price":null}],"total":1}""");
        Assert.Equal(3, c.Count(x => x.Breaking));
        Assert.Contains(c, x => x.Path == "/items/[]/id" && x.Kind == "Type changed Number → String");
        Assert.Contains(c, x => x.Path == "/items/[]/price" && x.Kind == "Now null");
        Assert.Contains(c, x => x.Path == "/items/[]/sku" && x.Kind == "Removed");
    }

    [Fact]
    public void OptionalFieldsComeFromBaselineItemsAndAddedFieldsAreNotes()
    {
        string a = """[{"id":1,"coupon":"c"},{"id":2}]""";
        Assert.Empty(Drift(a, """[{"id":3}]"""));                         // coupon was optional
        var c = Assert.Single(Drift(a, """[{"id":3},{"id":4,"note":{"x":1}}]"""));
        Assert.Equal(("/[]/note", "Added", false), (c.Path, c.Kind, c.Breaking)); // children of an added field are not repeated
        Assert.Equal("Missing from some items", Assert.Single(Drift(a, """[{"id":1},{"x":1}]"""), x => x.Breaking).Kind);
    }

    [Fact]
    public void EmptyPagesAreNotReportedAsRemovals() =>
        Assert.Empty(Drift("""{"items":[{"id":1}]}""", """{"items":[]}"""));

    [Fact]
    public void ReportNeverContainsValues()
    {
        string report = ContractDrift.Report(Drift("""{"token":"abc-secret-1","n":1}""", """{"token":7,"n":2}"""));
        Assert.StartsWith("Breaking changes: 1.", report);
        Assert.DoesNotContain("abc-secret-1", report);
    }

    [Fact]
    public void SanitizerKeepsTheContractAndCollectsRemovedValues()
    {
        var removed = new HashSet<string>();
        string json = """{"user":{"email":"ann@example.test","name":"Ann"},"access_token":"t0k3n-value","auth":{"pin":1234,"otp":["111222"]},"note":"Bearer abcdefghijkl","author":"Bob"}""";
        string clean = Sanitizer.Json(json, removed);
        Assert.Empty(Drift(json, clean));
        foreach (string s in new[] { "ann@example.test", "t0k3n-value", "1234", "111222", "Bearer abcdefghijkl" }) { Assert.Contains(s, removed); Assert.DoesNotContain(s, clean); }
        Assert.Contains("\"Ann\"", clean);
        Assert.Equal(0, Sanitizer.Leaks(clean, removed));
    }

    [Theory]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjMifQ.abcDEF123")]
    [InlineData("sk_live_51HxYzAbCdEf")]
    [InlineData("ghp_abcdefghijklmnopqrstuvwxyz0123")]
    [InlineData("AKIAABCDEFGHIJKLMNOP")]
    [InlineData("xoxb-1234567890-abc")]
    public void CredentialShapedValuesAreRemovedUnderAnyName(string secret)
    {
        var removed = new HashSet<string>();
        Assert.DoesNotContain(secret, Sanitizer.Json($$"""{"description":"{{secret}}"}""", removed));
    }

    [Fact]
    public void UrlKeepsPathAndDropsQueryValues()
    {
        var removed = new HashSet<string>();
        Assert.Equal("https://api.example.test/v1/orders?api_key=REDACTED&page=REDACTED",
            Sanitizer.Url("https://api.example.test/v1/orders?api_key=k3y-123456&page=2", removed));
        Assert.Contains("k3y-123456", removed);
        Assert.DoesNotContain("2", removed); // ordinary values are hidden but not treated as secrets
        Assert.Throws<ArgumentException>(() => Sanitizer.Url("file:///c:/x", removed));
    }

    private const string HarText = """
    {"log":{"entries":[
      {"request":{"method":"GET","url":"https://api.example.test/a.png","headers":[]},"response":{"status":200,"content":{"mimeType":"image/png","text":"x"}}},
      {"request":{"method":"GET","url":"https://api.example.test/v1/me?session=s355ion-zz9","headers":[{"name":"Authorization","value":"Bearer hdr-secret-123456"},{"name":"Host","value":"api.example.test"}],"cookies":[{"name":"sid","value":"cookie-val-98765"}]},
       "response":{"status":200,"headers":[{"name":"Set-Cookie","value":"sid=resp-cookie-555"}],"content":{"mimeType":"application/json; charset=utf-8","encoding":"base64","text":"BODY"}}}
    ]}}
    """;

    [Fact]
    public void HarExportCarriesNoHeaderCookieQueryOrBodySecret()
    {
        string body = """{"id":5,"refresh_token":"rt-abcdef-777","email":"x@y.test"}""";
        string har = HarText.Replace("BODY", Convert.ToBase64String(Encoding.UTF8.GetBytes(body)));
        var r = Assert.Single(Har.JsonResponses(har));
        Assert.Equal(("GET", 200, "application/json"), (r.Method, r.Status, r.ContentType));
        var removed = new HashSet<string>();
        Har.CollectExcluded(har, removed);
        Assert.DoesNotContain("api.example.test", removed);
        string capsule = CapsuleFile.Build(r, Sanitizer.Json(r.Body, removed), removed, out int leaks);
        Assert.Equal(0, leaks);
        foreach (string s in new[] { "hdr-secret-123456", "cookie-val-98765", "resp-cookie-555", "s355ion-zz9", "rt-abcdef-777", "x@y.test" })
            Assert.DoesNotContain(s, capsule);
        Assert.Contains("https://api.example.test/v1/me?session=REDACTED", capsule);
        var plus = new HashSet<string> { "a+b&c=secret" };
        Assert.Equal(1, Sanitizer.Leaks(CapsuleFile.Build(r, """{"note":"a+b&c=secret"}""", plus, out _), plus)); // escaping cannot hide a value
    }

    [Fact]
    public void SanitizingTwiceIsStableAndFindsNoLeak()
    {
        var first = new HashSet<string>();
        string once = Sanitizer.Json("""{"password":"pw-123456","n":{"token":"tk-123456"}}""", first);
        var second = new HashSet<string>(first);
        string twice = Sanitizer.Json(once, second);
        Assert.Equal(once, twice);
        Assert.DoesNotContain(Sanitizer.Mask, second);
        Assert.Equal(0, Sanitizer.Leaks(twice, second));
    }

    [Fact]
    public void LeakCheckCatchesAValueThatSlipsThrough() =>
        Assert.Equal(1, Sanitizer.Leaks("""{"x":"cookie-val-98765"}""", new HashSet<string> { "cookie-val-98765" }));

    [Fact]
    public void NotAHarIsRejected() => Assert.Throws<ArgumentException>(() => Har.JsonResponses("""{"a":1}"""));
}
