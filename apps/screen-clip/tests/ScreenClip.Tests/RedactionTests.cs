using System.IO.Compression;
using ScreenClip.Core;
using Xunit;

namespace ScreenClip.Tests;

public class RedactionTests
{
    private static byte[] Image(int w, int h, byte value) { var b = new byte[w * h * 4]; Array.Fill(b, value); return b; }

    [Fact]
    public void MasksAreClippedToTheCapture()
    {
        var m = Redaction.ParseMasks("-5, -5, 20, 20\n90, 40, 50, 50\n\n 10 ,10, 5, 5 ", 100, 60);
        Assert.Equal([new MaskRect(0, 0, 15, 15), new MaskRect(90, 40, 10, 20), new MaskRect(10, 10, 5, 5)], m);
    }

    [Theory]
    [InlineData("1, 2, 3, 4\r5, 6, 7, 8")]      // WinUI TextBox line breaks
    [InlineData("1, 2, 3, 4\r\n5, 6, 7, 8")]
    [InlineData("1, 2, 3, 4\n5, 6, 7, 8")]
    public void EveryLineBreakStyleSeparatesAreas(string text) =>
        Assert.Equal([new MaskRect(1, 2, 3, 4), new MaskRect(5, 6, 7, 8)], Redaction.ParseMasks(text, 100, 60));

    [Theory]
    [InlineData("1,2,3")]
    [InlineData("a,b,c,d")]
    [InlineData("0,0,0,5")]
    [InlineData("200,0,5,5")]
    [InlineData("1.5,0,5,5")]
    public void BadMasksAreRejectedWithTheLine(string text) =>
        Assert.Contains("Line 1", Assert.Throws<ArgumentException>(() => Redaction.ParseMasks(text, 100, 60)).Message);

    [Fact]
    public void TooManyMasksAreRejected() =>
        Assert.Throws<ArgumentException>(() => Redaction.ParseMasks(string.Join('\n', Enumerable.Repeat("0,0,1,1", Redaction.MaxMasks + 1)), 10, 10));

    [Fact]
    public void ApplyBlacksOutOnlyTheMasks()
    {
        byte[] px = Image(10, 6, 200);
        var masks = new[] { new MaskRect(2, 1, 3, 2), new MaskRect(8, 5, 2, 1) };
        Assert.Equal(8, Redaction.Leaks(px, 10, 6, masks));
        Redaction.Apply(px, 10, 6, masks);
        Assert.Equal(0, Redaction.Leaks(px, 10, 6, masks));
        Assert.Equal(200, px[(0 * 10 + 0) * 4]);        // outside: untouched
        Assert.Equal(200, px[(1 * 10 + 5) * 4 + 2]);    // just right of the first mask
        Assert.Equal(0, px[(2 * 10 + 4) * 4 + 1]);      // inside
    }

    [Fact]
    public void ASingleNonBlackPixelCountsAsALeak()
    {
        byte[] px = Image(4, 4, 0); for (int i = 3; i < px.Length; i += 4) px[i] = 255;
        px[(3 * 4 + 3) * 4 + 2] = 1;
        Assert.Equal(1, Redaction.Leaks(px, 4, 4, [new MaskRect(0, 0, 4, 4)]));
        Assert.Throws<ArgumentException>(() => Redaction.Leaks(px, 5, 4, [new MaskRect(0, 0, 1, 1)]));
    }

    [Fact]
    public void BundleHoldsOnlyTheReportAndTheScreenshot()
    {
        byte[] png = [0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10, 1, 2, 3];
        using var stream = new MemoryStream();
        Bundle.Write(stream, "# Bug report\n", png);
        stream.Position = 0;
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        Assert.Equal(["report.md", "screenshot.png"], zip.Entries.Select(e => e.FullName).Order());
        using var reader = new StreamReader(zip.GetEntry("report.md")!.Open());
        Assert.Contains("![Screenshot](screenshot.png)", reader.ReadToEnd());
        Assert.All(zip.Entries, e => Assert.Equal(2000, e.LastWriteTime.Year));
        Assert.Throws<ArgumentException>(() => Bundle.Write(new MemoryStream(), "x", [1, 2, 3]));
    }

    [Fact]
    public void DragOnAHalfSizePreviewCoversEveryPixelUnderTheBox()
    {
        // Preview shown at half size: 10.2..30.7 shown -> 20.4..61.4 captured, rounded outward to 20..62.
        var m = Redaction.FromDrag(30.7, 25.0, 10.2, 5.1, 50, 30, 100, 60);
        Assert.Equal(new MaskRect(20, 10, 42, 40), m);
    }

    [Fact]
    public void DragIsClippedToTheCaptureAndClicksAddNothing()
    {
        Assert.Equal(new MaskRect(90, 0, 10, 60), Redaction.FromDrag(90, -10, 140, 99, 100, 60, 100, 60));
        Assert.Null(Redaction.FromDrag(40, 40, 40.5, 40.5, 100, 60, 100, 60));
        Assert.Null(Redaction.FromDrag(0, 0, 10, 10, 0, 0, 100, 60));
    }

    [Fact]
    public void DraggedAreaRoundTripsThroughTheTextForm()
    {
        var m = new MaskRect(12, 34, 56, 7);
        Assert.Equal("12, 34, 56, 7", Redaction.Format(m));
        Assert.Equal([m], Redaction.ParseMasks(Redaction.Format(m), 100, 60));
    }
}
