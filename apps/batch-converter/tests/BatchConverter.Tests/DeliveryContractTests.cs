using BatchConverter.Core;
using Xunit;

namespace BatchConverter.Tests;

public sealed class DeliveryContractTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("delivery-tests-").FullName;
    public void Dispose() => Directory.Delete(root, recursive: true);

    private static byte[] Jpeg(int w, int h, int components = 3, byte sof = 0xC0, params byte[][] segments)
    {
        var b = new List<byte> { 0xFF, 0xD8 };
        foreach (var s in segments) b.AddRange(s);
        b.AddRange([0xFF, sof, 0x00, (byte)(8 + components * 3), 8, (byte)(h >> 8), (byte)h, (byte)(w >> 8), (byte)w, (byte)components]);
        for (int i = 0; i < components; i++) b.AddRange([(byte)(i + 1), 0x11, 0]);
        b.AddRange([0xFF, 0xDA, 0x00, 0x08, 1, 1, 0, 0, 0x3F, 0]); // scan header
        b.AddRange([0x12, 0xFF, 0x00, 0x34, 0xFF, 0xD0, 0x56]);      // entropy data with stuffing and a restart marker
        b.AddRange([0xFF, 0xD9]);
        return b.ToArray();
    }

    private static byte[] App(byte marker, string id)
    {
        var body = System.Text.Encoding.ASCII.GetBytes(id).Concat(new byte[] { 1, 2, 3 }).ToArray();
        return [0xFF, marker, (byte)((body.Length + 2) >> 8), (byte)(body.Length + 2), .. body];
    }

    [Fact]
    public void InspectorReadsFrameAndMetadataIndependentlyOfCodec()
    {
        var info = JpegInspector.Inspect(Jpeg(1200, 800, segments: [App(0xE1, "Exif\0\0"), App(0xE2, "ICC_PROFILE\0"), App(0xFE, "hi")]));
        Assert.Null(info.Error);
        Assert.Equal((1200, 800, 3), (info.Width, info.Height, info.Components));
        Assert.True(info.HasExif && info.HasIcc && info.HasComment && info.HasEndMarker);
        Assert.False(info.HasXmp || info.HasIptc || info.Progressive);
        Assert.True(JpegInspector.Inspect(Jpeg(10, 10, sof: 0xC2)).Progressive);
    }

    [Theory]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, "start-of-image")]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x40, 0x00 }, "overruns")]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 }, "no frame header")]
    public void InspectorRejectsMalformedFiles(byte[] data, string error) =>
        Assert.Contains(error, JpegInspector.Inspect(data).Error, StringComparison.Ordinal);

    [Fact]
    public void InspectorRejectsTruncatedScanAndArithmeticCoding()
    {
        var full = Jpeg(100, 100);
        Assert.NotNull(JpegInspector.Inspect(full.AsSpan(0, full.Length - 2)).Error);
        Assert.Contains("unsupported", JpegInspector.Inspect(Jpeg(100, 100, sof: 0xC9)).Error, StringComparison.Ordinal);
    }

    [Fact]
    public void CheckReportsEveryViolatedRule()
    {
        var c = new DeliveryContract(1000, 1000, 100_000) { Canvas = CanvasMode.Pad };
        var bad = JpegInspector.Inspect(Jpeg(1000, 999, components: 4, segments: [App(0xE1, "http://ns.adobe.com/xap/1.0/\0"), App(0xED, "Photoshop 3.0\0")]));
        var v = c.Check(bad, 100_001);
        Assert.Equal(4, v.Count);
        Assert.Contains(v, x => x.Contains("4 colour components", StringComparison.Ordinal));
        Assert.Contains(v, x => x.Contains("exactly 1000×1000", StringComparison.Ordinal));
        Assert.Contains(v, x => x == "100,001 bytes exceeds 100,000.");
        Assert.Contains(v, x => x == "Metadata present: XMP, IPTC.");
        Assert.Empty(c.Check(JpegInspector.Inspect(Jpeg(1000, 1000)), 100_000));
    }

    [Fact]
    public void FitModeEnforcesMinimumLongestSide()
    {
        var c = new DeliveryContract(2000, 2000, 500_000) { MinLongestSide = 1000 };
        Assert.Contains(c.Check(JpegInspector.Inspect(Jpeg(999, 400)), 10), x => x.Contains("below 1000", StringComparison.Ordinal));
        Assert.Empty(c.Check(JpegInspector.Inspect(Jpeg(400, 1000)), 10));
    }

    [Fact]
    public void PlanNeverUpscalesAndReportsInfeasibleMinimum()
    {
        var pad = new DeliveryContract(1000, 1000, 100_000) { Canvas = CanvasMode.Pad, MinLongestSide = 500 };
        Assert.Equal(new DeliveryPlan(1000, 500, 1000, 1000, 0, 250, null), pad.Plan(4000, 2000));
        Assert.Equal(new DeliveryPlan(600, 300, 1000, 1000, 200, 350, null), pad.Plan(600, 300));
        var small = pad.Plan(400, 300);
        Assert.Equal((400u, 300u), (small.ContentWidth, small.ContentHeight));
        Assert.Contains("never upscaled", small.Infeasible, StringComparison.Ordinal);
        var fit = new DeliveryContract(1200, 800, 100_000).Plan(3000, 3000);
        Assert.Equal(new DeliveryPlan(800, 800, 800, 800, 0, 0, null), fit);
    }

    [Fact]
    public void ReduceKeepsCanvasAndStopsAtMinimum()
    {
        var pad = new DeliveryContract(1000, 1000, 100_000) { Canvas = CanvasMode.Pad, MinLongestSide = 500 };
        var plan = pad.Plan(4000, 2000);
        Assert.Equal(new DeliveryPlan(850, 425, 1000, 1000, 75, 287, null), pad.Reduce(plan, 0.85));
        Assert.Null(pad.Reduce(plan, 0.49));
        var fit = new DeliveryContract(1600, 1600, 100_000);
        Assert.Equal(new DeliveryPlan(800, 400, 800, 400, 0, 0, null), fit.Reduce(fit.Plan(1600, 800), 0.5));
    }

    [Fact]
    public void DownscaleIsCoverageWeightedAverage()
    {
        // 4→2: black+white pairs average to 127.5, rounded to 128.
        byte[] P(params byte[] v) => v.SelectMany(x => new byte[] { x, x, x, 255 }).ToArray();
        Assert.Equal(P(128, 128), Pixels.Downscale(P(0, 255, 0, 255), 4, 1, 2, 1));
        // 3→2: pixel 0 covers [0,1.5) = (0 + 0.5·90)/1.5 = 30; pixel 1 covers [1.5,3) = (0.5·90 + 255)/1.5 = 200.
        Assert.Equal(P(30, 200), Pixels.Downscale(P(0, 90, 255), 3, 1, 2, 1));
        Assert.Throws<ArgumentException>(() => Pixels.Downscale(P(0, 0), 2, 1, 3, 1));
    }

    [Fact]
    public void ComposeFlattensTransparencyOntoBackgroundAndPads()
    {
        // One fully transparent pixel and one half-transparent red pixel (premultiplied) on a 4×1 blue canvas at x=1.
        byte[] content = [0, 0, 0, 0, 0, 0, 128, 128];
        var canvas = Pixels.Compose(content, 2, 1, 4, 1, 1, 0, (0, 0, 255));
        Assert.Equal(new byte[] { 255, 0, 0, 255, 255, 0, 0, 255, 127, 0, 128, 255, 255, 0, 0, 255 }, canvas);
    }

    [Theory]
    [InlineData("{name}", "IMG 01.png", 3, "IMG 01.jpg")]
    [InlineData("sku-{index:0000}", "a.png", 7, "sku-0007.jpg")]
    [InlineData("{name}_{index}", "con.png", 2, "con_2.jpg")]
    [InlineData("{name}", "con.png", 1, "_con.jpg")]
    [InlineData("{name}", "...png", 5, "image-5.jpg")]
    public void NamesAreSafe(string pattern, string source, int index, string expected) =>
        Assert.Equal(expected, DeliveryNames.Resolve(pattern, source, index));

    [Theory]
    [InlineData("fixed")]
    [InlineData("{nme}")]
    [InlineData("")]
    public void BadPatternsAreRejected(string pattern) =>
        Assert.Throws<ArgumentException>(() => DeliveryNames.ValidatePattern(pattern));

    [Fact]
    public void ContractRoundTripsAndRejectsTyposAndInvalidValues()
    {
        var c = new DeliveryContract(2000, 2000, 1_000_000)
        { Name = "Shop main image", Revision = 3, Canvas = CanvasMode.Pad, MinLongestSide = 1000, Background = "#F0F0F0", NamePattern = "{name}-main" };
        string json = ContractFile.Serialize(c);
        Assert.Contains("\"canvas\": \"Pad\"", json, StringComparison.Ordinal);
        Assert.Equal(c, ContractFile.Parse(json));
        Assert.Throws<ArgumentException>(() => ContractFile.Parse(json.Replace("\"minLongestSide\"", "\"minLongestSize\"", StringComparison.Ordinal)));
        Assert.Throws<ArgumentException>(() => ContractFile.Parse(json.Replace("#F0F0F0", "white", StringComparison.Ordinal)));
        Assert.Throws<ArgumentException>(() => ContractFile.Parse(json.Replace("windows-foundry/delivery-contract@1", "other@9", StringComparison.Ordinal)));
        string path = Path.Combine(root, "c.json");
        ContractFile.Save(path, c);
        ContractFile.Save(path, c with { Revision = 4 });
        Assert.Equal(4, ContractFile.Load(path).Revision);
    }

    [Fact]
    public void ManifestNeutralisesFormulasAndNeverOverwrites()
    {
        var c = new DeliveryContract(100, 100, 10_000);
        DeliveryRow[] rows = [new(1, "=cmd.jpg", "ab", "PASS", "=cmd.jpg", "cd", 100, 50, 9000, 0.9, ContentWidth: 100, ContentHeight: 40), DeliveryRow.Failed(2, "b.png", "ef", "FAIL", "too big, even at floor")];
        DeliveryManifest.Write(root, c, rows);
        string csv = File.ReadAllText(Path.Combine(root, DeliveryManifest.FileName));
        Assert.Contains("1,'=cmd.jpg,ab,PASS,'=cmd.jpg,cd,100,50,100,40,9000,0.900,", csv, StringComparison.Ordinal);
        Assert.Contains("2,b.png,ef,FAIL,,,,,,,,,\"too big, even at floor\"", csv, StringComparison.Ordinal);
        Assert.Equal(c, ContractFile.Load(Path.Combine(root, DeliveryManifest.ContractFileName)));
        Assert.Throws<IOException>(() => DeliveryManifest.Write(root, c, rows));
    }
}
