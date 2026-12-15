using DuplicateFinder.Core;
using Xunit;

namespace DuplicateFinder.Tests;

public class VisualSignatureTests
{
    private static byte[] Scene(int seed, int w = 128, int h = 96, int brighten = 0)
    {
        var rng = new Random(seed);
        var px = new byte[w * h];
        var blobs = Enumerable.Range(0, 12).Select(_ => (X: rng.Next(w), Y: rng.Next(h), R: rng.Next(8, 30), V: rng.Next(256))).ToArray();
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int v = 90;
                foreach (var b in blobs) if ((x - b.X) * (x - b.X) + (y - b.Y) * (y - b.Y) < b.R * b.R) v = b.V;
                px[y * w + x] = (byte)Math.Min(255, v * 9 / 10 + brighten);
            }
        return px;
    }

    [Fact]
    public void IdenticalPixelsHaveZeroDistance()
    {
        var a = VisualSignature.FromGray(Scene(1), 128, 96);
        Assert.Equal(0, VisualSignature.Distance(a, VisualSignature.FromGray(Scene(1), 128, 96)), 6);
    }

    [Fact]
    public void BrighterCopyStaysCloseAndDifferentPhotoDoesNot()
    {
        var original = VisualSignature.FromGray(Scene(1), 128, 96);
        double brighter = VisualSignature.Distance(VisualSignature.FromGray(Scene(1, brighten: 20), 128, 96), original);
        double other = VisualSignature.Distance(VisualSignature.FromGray(Scene(2), 128, 96), original);
        Assert.True(brighter < 0.05, $"brighter copy distance {brighter}");
        Assert.True(other > 0.5, $"different photo distance {other}");
    }

    [Fact]
    public void RejectsImagesTooSmallToCompare() =>
        Assert.Throws<ArgumentException>(() => VisualSignature.FromGray(new byte[16 * 16], 16, 16));
}
