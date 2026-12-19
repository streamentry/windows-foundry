using System.IO.Compression;
using ScreenClip.Core;
using Xunit;

namespace ScreenClip.Tests;

/// <summary>
/// Redaction cases ported from the unmerged products/bug-capsule-redaction branch (2026-12-16/17) and run against this
/// app's own mask, drag and bundle verification code.
/// </summary>
public sealed class RedactionRegressionTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("capsule-redaction-").FullName;
    public void Dispose() => Directory.Delete(root, recursive: true);

    private static byte[] Filled(int w, int h, byte value)
    {
        var px = new byte[w * h * 4];
        Array.Fill(px, value);
        return px;
    }

    [Fact]
    public void MasksPartlyOutsideTheFrameAreClippedAndTheVisiblePartIsCovered()
    {
        Assert.Equal(new MaskRect(0, 0, 15, 15), new MaskRect(-5, -5, 20, 20).Within(100, 60));
        Assert.Equal(new MaskRect(90, 40, 10, 20), new MaskRect(90, 40, 50, 50).Within(100, 60));
        Assert.Null(new MaskRect(200, 0, 5, 5).Within(100, 60));
        Assert.Equal(new MaskRect(0, 0, 100, 60), new MaskRect(0, 0, int.MaxValue, int.MaxValue).Within(100, 60));

        var masks = new MaskRect[] { new(-5, -5, 20, 20), new(90, 40, 50, 50) };
        var masked = Redaction.Apply(Filled(100, 60, 200), 100, 60, masks);
        Assert.Equal(0, Redaction.Leaks(masked, 100, 60, masks));
        Assert.Equal(0, Redaction.Leaks(masked, 100, 60, [new(0, 0, 15, 15), new(90, 40, 10, 20)]));
        Assert.Throws<ArgumentException>(() => Redaction.Apply(Filled(100, 60, 200), 100, 60, [new(200, 0, 5, 5)]));
    }

    [Theory]
    [InlineData("1,2,3")]
    [InlineData("a,b,c,d")]
    [InlineData("0,0,0,5")]
    [InlineData("1.5,0,5,5")]
    [InlineData("1, 2, 3, 4\r5, 6, 7, 8")]   // WinUI text boxes separate lines with \r alone
    [InlineData("1, 2, 3, 4\r\n5, 6, 7, 8")]
    [InlineData("1, 2, 3, 4\n5, 6, 7, 8")]
    public void MalformedOrMultiLineTypedMasksAreRefusedNotMerged(string text) =>
        Assert.Throws<FormatException>(() => MaskRect.Parse(text));

    [Fact]
    public void ApplyBlacksOutOnlyTheMasksAndLeavesTheReviewedCopyUntouched()
    {
        byte[] px = Filled(10, 6, 200);
        var masks = new MaskRect[] { new(2, 1, 3, 2), new(8, 5, 2, 1) };
        Assert.Equal(8, Redaction.Leaks(px, 10, 6, masks));
        var masked = Redaction.Apply(px, 10, 6, masks);
        Assert.Equal(0, Redaction.Leaks(masked, 10, 6, masks));
        Assert.Equal(200, px[(2 * 10 + 4) * 4 + 1]);          // input is not modified
        Assert.Equal(200, masked[(0 * 10 + 0) * 4]);          // outside: untouched
        Assert.Equal(200, masked[(1 * 10 + 5) * 4 + 2]);      // just right of the first mask
        Assert.Equal(new byte[] { 0, 0, 0, 255 }, masked.AsSpan((2 * 10 + 4) * 4, 4).ToArray()); // inside: opaque black
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void ASingleNonBlackChannelValueCountsAsALeak(int channel)
    {
        byte[] px = Filled(4, 4, 0);
        for (int i = 3; i < px.Length; i += 4) px[i] = 255;
        px[(3 * 4 + 3) * 4 + channel] = 1;
        Assert.Equal(1, Redaction.Leaks(px, 4, 4, [new(0, 0, 4, 4)]));
    }

    [Fact]
    public void DragOnAHalfSizePreviewCoversEveryPixelUnderTheBox()
    {
        // Shown at half size: 10.25..30.75 × 5.25..25 shown -> 20.5..61.5 × 10.5..50 picture, rounded outward.
        Assert.Equal(new MaskRect(20, 10, 42, 40), MaskRect.FromPreviewBox(10.25, 5.25, 20.5, 19.75, 50, 30, 100, 60));
        Assert.Equal(new MaskRect(20, 10, 42, 40), MaskRect.FromPreviewBox(30.75, 25, -20.5, -19.75, 50, 30, 100, 60));
    }

    [Fact]
    public void DragUsesEachAxisScaleSoTheBottomRowIsNotMissed()
    {
        // A 100×61 picture laid out at 50×30 (layout rounding). Scaling the height by the width ratio (2) stopped at row 59
        // and left row 60 visible under a box drawn to the bottom edge; the height ratio covers all 61 rows.
        Assert.Equal(new MaskRect(0, 0, 100, 61), MaskRect.FromPreviewBox(0, 0, 50, 30, 50, 30, 100, 61));
    }

    [Fact]
    public void DragIsClippedToThePictureAndClicksAddNothing()
    {
        Assert.Equal(new MaskRect(90, 0, 10, 60), MaskRect.FromPreviewBox(90, -10, 50, 109, 100, 60, 100, 60));
        Assert.Null(MaskRect.FromPreviewBox(40, 40, 0.5, 0.5, 100, 60, 100, 60));
        Assert.Null(MaskRect.FromPreviewBox(0, 0, 10, 10, 0, 0, 100, 60));
        Assert.Null(MaskRect.FromPreviewBox(0, 0, double.NaN, 10, 100, 60, 100, 60));
    }

    [Fact]
    public void DraggedMaskRoundTripsThroughTheTypedForm()
    {
        var m = new MaskRect(12, 34, 56, 7);
        Assert.Equal(m, MaskRect.Parse(m.ToString()));
    }

    /// <summary>
    /// The branch's seeded secret window (secret-window.ps1), rebuilt in memory: a white 882×611 frame with four pure-red
    /// secret blocks at seeded positions and one 200×60 pure-green block that must stay visible. Each block is masked by a
    /// drag on a preview shown at 0.62 scale with fractional pointer positions, exported through the real bundle writer and
    /// decoded from the ZIP. Expected: 0 red pixels and all 12,000 green pixels kept, for seeds 1–5.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void SeededSecretWindowExportsWithNoSecretPixelsAndKeepsTheRest(int seed)
    {
        const int W = 882, H = 611;
        const double Shown = 0.62;
        var px = Filled(W, H, 255);
        var rng = new Random(seed);
        var masks = new List<MaskRect>();
        for (int i = 0; i < 4; i++)
        {
            int x = 30 + i * 200 + rng.Next(0, 40), y = 40 + rng.Next(0, 300), w = 120 + rng.Next(0, 40), h = 40 + rng.Next(0, 60);
            Paint(px, W, x, y, w, h, r: 255, g: 0, b: 0);
            // The pointer lands inside the block's shown edges (up to 0.3 shown pixels in): outward rounding must still cover it.
            double l = x * Shown + 0.3, t = y * Shown + 0.3, r = (x + w) * Shown - 0.3, b = (y + h) * Shown - 0.3;
            var mask = MaskRect.FromPreviewBox(l, t, r - l, b - t, W * Shown, H * Shown, W, H);
            Assert.NotNull(mask);
            masks.Add(mask.Value);
        }
        Paint(px, W, 400, 470, 200, 60, r: 0, g: 255, b: 0);

        string path = Path.Combine(root, $"seed-{seed}.zip");
        var report = new Report("Save button does nothing", "1. Open the form\n2. Click Save", "Saved", "Nothing happens", "");
        Assert.Empty(CapsuleBundle.Write(path, report, [new CapsuleStep("Form after Save", px, W, H, masks)], new(), new([])));

        using var zip = ZipFile.OpenRead(path);
        using var stream = zip.GetEntry(CapsuleBundle.StepFile(0))!.Open();
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        var image = Png.Decode(buffer.ToArray());
        int red = 0, green = 0;
        for (int i = 0; i < image.Bgra.Length; i += 4)
        {
            if (image.Bgra[i + 2] == 255 && image.Bgra[i + 1] == 0 && image.Bgra[i] == 0) red++;
            else if (image.Bgra[i + 1] == 255 && image.Bgra[i + 2] == 0 && image.Bgra[i] == 0) green++;
        }
        Assert.Equal(0, red);
        Assert.Equal(12_000, green);
    }

    private static void Paint(byte[] px, int width, int x, int y, int w, int h, byte r, byte g, byte b)
    {
        for (int row = y; row < y + h; row++)
            for (int col = x; col < x + w; col++)
            {
                int o = (row * width + col) * 4;
                px[o] = b; px[o + 1] = g; px[o + 2] = r; px[o + 3] = 255;
            }
    }
}
