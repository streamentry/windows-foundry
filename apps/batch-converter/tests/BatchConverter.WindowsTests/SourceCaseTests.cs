using BatchConverter.Core;
using BatchConverter.Windows;
using Xunit;

namespace BatchConverter.WindowsTests;

/// <summary>
/// Source cases ported from the products/delivery-converter-verified comparison (Caesium CLT, NConvert, XnConvert),
/// where the incumbents delivered damaged or wrong files. Each is checked against this app's delivery pipeline.
/// </summary>
public sealed class SourceCaseTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("delivery-cases-").FullName;
    public void Dispose() => Directory.Delete(root, recursive: true);

    private string Folder(string name) => Directory.CreateDirectory(Path.Combine(root, name)).FullName;
    private string Output(string source) => DeliveryPaths.CreateOutput(source, Folder("outputs"));

    private static bool Near(byte[] p, int w, int x, int y, (int R, int G, int B) c, int tolerance = 40)
    {
        int o = (y * w + x) * 4;
        return Math.Abs(p[o + 2] - c.R) <= tolerance && Math.Abs(p[o + 1] - c.G) <= tolerance && Math.Abs(p[o] - c.B) <= tolerance;
    }

    // Windows imaging decodes a truncated JPEG without an error and fills the missing rows, so without a source check
    // a damaged photo is delivered as a compliant file. NConvert and XnConvert delivered all 15 such files per set.
    [Theory]
    [InlineData(0.4)]
    [InlineData(0.9)]
    public async Task TruncatedJpegIsNeverDelivered(double keep)
    {
        string source = Folder("truncated");
        string path = Path.Combine(source, "IMG_0001.jpg");
        await Fixtures.CreateAsync(path, Kind.Photo, 1600, 1200);
        byte[] whole = await File.ReadAllBytesAsync(path);
        Assert.Null(JpegInspector.Inspect(whole).Error);
        await File.WriteAllBytesAsync(path, whole[..(int)(whole.Length * keep)]);
        string output = Output(source);

        var row = await DeliveryRunner.ConvertAsync(path, output, 1, DeliveryBenchmarkTests.FitContract, CancellationToken.None);

        Assert.Equal("FAIL", row.Result);
        Assert.Null(row.OutputFile);
        Assert.Contains("damaged or incomplete", string.Join(" ", row.Reasons ?? []), StringComparison.Ordinal);
        Assert.NotNull(row.SourceSha256);
        Assert.Empty(Directory.EnumerateFileSystemEntries(output));
    }

    // PNG contents saved with a .jpg name. Caesium wrote them back as PNG bytes under a .jpg name; NConvert turned
    // transparent backgrounds black. This app decodes by content and flattens transparency onto the contract background.
    [Theory]
    [InlineData(Kind.Photo)]
    [InlineData(Kind.AlphaProduct)]
    public async Task PngNamedJpgIsDeliveredAsRealJpegOnTheBackground(Kind kind)
    {
        string source = Folder("png-named-jpg");
        string path = Path.Combine(source, "IMG_0002.jpg");
        await Fixtures.CreateAsync(path, kind, 1000, 800, encodeAs: ".png");
        Assert.Equal(0x89, (await File.ReadAllBytesAsync(path))[0]);
        string output = Output(source);
        var contract = DeliveryBenchmarkTests.FitContract with { Background = "#FFFFFF" };

        var row = await DeliveryRunner.ConvertAsync(path, output, 1, contract, CancellationToken.None);

        Assert.Equal("PASS", row.Result);
        string outPath = Path.Combine(output, row.OutputFile!);
        byte[] bytes = await File.ReadAllBytesAsync(outPath);
        Assert.Empty(contract.Check(JpegInspector.Inspect(bytes), bytes.Length));
        var (px, w, h) = await Fixtures.DecodeAsync(outPath);
        Assert.Equal((1000, 800), (w, h));
        if (kind == Kind.AlphaProduct)
        {
            Assert.True(Near(px, w, 2, 2, (255, 255, 255), 12), "transparent corner must be the white background, not black");
            Assert.True(Near(px, w, w / 2, h / 2, (60, 160, 40)), "product colour changed");
        }
        else
        {
            Assert.True(Near(px, w, w / 8, h / 8, (230, 0, 0)), "top-left marker wrong");
            Assert.True(Near(px, w, w * 7 / 8, h * 7 / 8, (0, 0, 230)), "bottom-right marker wrong");
        }
    }

    // 48 MP, as large as the branch's 34–50 MP set, stored sideways with EXIF orientation 6: Caesium delivered such
    // photos sideways. It must arrive upright at the fitted size.
    [Fact]
    public async Task LargeRotatedPhotoIsDeliveredUprightAtTheFittedSize()
    {
        string source = Folder("large");
        string path = Path.Combine(source, "IMG_0003.jpg");
        await Fixtures.CreateAsync(path, Kind.Photo, 8000, 6000, orientation: 6);
        string output = Output(source);

        var row = await DeliveryRunner.ConvertAsync(path, output, 1, DeliveryBenchmarkTests.FitContract, CancellationToken.None);

        Assert.Equal("PASS", row.Result);
        var (px, w, h) = await Fixtures.DecodeAsync(Path.Combine(output, row.OutputFile!));
        Assert.Equal((1600, 1200), (w, h));
        Assert.True(Near(px, w, w / 8, h / 8, (230, 0, 0)), "not upright: top-left marker wrong");
        Assert.True(Near(px, w, w * 7 / 8, h * 7 / 8, (0, 0, 230)), "not upright: bottom-right marker wrong");
    }

    // Main's documented limit: sources over 60 MP are refused with a reason and nothing is written.
    [Fact]
    public async Task SourceOverSixtyMegapixelsIsRefusedWithAReason()
    {
        string source = Folder("oversize");
        string path = Path.Combine(source, "IMG_0004.jpg");
        await Fixtures.CreateAsync(path, Kind.SharpText, 9100, 6800);
        string output = Output(source);

        var row = await DeliveryRunner.ConvertAsync(path, output, 1, DeliveryBenchmarkTests.FitContract, CancellationToken.None);

        Assert.NotEqual("PASS", row.Result);
        Assert.Contains("60 megapixels", string.Join(" ", row.Reasons ?? []), StringComparison.Ordinal);
        Assert.Empty(Directory.EnumerateFileSystemEntries(output));
    }
}
