using DuplicateFinder.Core;
using Xunit;

namespace DuplicateFinder.Tests;

public class VisualSignatureTests
{
    /// <summary>Synthetic grey scene: flat background with 12 discs; <paramref name="moved"/> shifts one disc (a burst frame).</summary>
    internal static byte[] Scene(int seed, int w = 128, int h = 96, int brighten = 0, int moved = 0)
    {
        var rng = new Random(seed);
        var px = new byte[w * h];
        var blobs = Enumerable.Range(0, 12).Select(_ => (X: rng.Next(w), Y: rng.Next(h), R: rng.Next(8, 30), V: rng.Next(256))).ToArray();
        if (moved != 0) blobs[0] = blobs[0] with { X = blobs[0].X + moved, Y = blobs[0].Y + moved / 2 };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int v = 90;
                foreach (var b in blobs) if ((x - b.X) * (x - b.X) + (y - b.Y) * (y - b.Y) < b.R * b.R) v = b.V;
                px[y * w + x] = (byte)Math.Min(255, v * 9 / 10 + brighten);
            }
        return px;
    }

    internal static VisualSignature Sign(byte[] grey, int w = 128, int h = 96) => VisualSignature.FromGray(grey, w, h);

    /// <summary>The centred 90% of a scene, scaled back up by nearest neighbour: a light crop.</summary>
    internal static byte[] Crop(byte[] px, int w = 128, int h = 96)
    {
        var result = new byte[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                result[y * w + x] = px[(int)(h * 0.05 + y * 0.9) * w + (int)(w * 0.05 + x * 0.9)];
        return result;
    }

    [Fact]
    public void IdenticalPixelsHaveZeroDistance() =>
        Assert.Equal(0, VisualSignature.Distance(Sign(Scene(1)), Sign(Scene(1))), 6);

    [Fact]
    public void BrighterOrCroppedCopyStaysCloseAndDifferentPhotoDoesNot()
    {
        var original = Sign(Scene(1));
        double brighter = VisualSignature.Distance(Sign(Scene(1, brighten: 20)), original);
        double cropped = VisualSignature.Distance(Sign(Crop(Scene(1))), original);
        double other = VisualSignature.Distance(Sign(Scene(2)), original);
        Assert.True(brighter < 0.05, $"brighter copy distance {brighter}");
        Assert.True(cropped <= VisualSignature.Threshold, $"cropped copy distance {cropped}");
        Assert.True(other > 0.5, $"different photo distance {other}");
    }

    [Fact]
    public void EarlyStopStillReportsAboveTheLimit()
    {
        var a = Sign(Scene(1));
        var b = Sign(Scene(2));
        double full = VisualSignature.Distance(a, b);
        double stopped = VisualSignature.Distance(a, b, VisualSignature.Threshold);
        Assert.True(stopped > VisualSignature.Threshold);
        Assert.True(stopped <= full);
        var near = Sign(Scene(1, brighten: 20));
        Assert.Equal(VisualSignature.Distance(near, a), VisualSignature.Distance(near, a, VisualSignature.Threshold));
    }

    [Fact]
    public void RejectsImagesTooSmallToCompare() =>
        Assert.Throws<ArgumentException>(() => VisualSignature.FromGray(new byte[16 * 16], 16, 16));
}
