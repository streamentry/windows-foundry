using BatchConverter.Core;
using Xunit;

namespace BatchConverter.Tests;

public class LogicTests
{
    [Fact]
    public void FitsWithoutUpscalingOrStretching()
    {
        var c = new DeliveryContract(1200, 1200, 500_000);
        Assert.Equal((1200u, 600u), c.Fit(4000, 2000));
        Assert.Equal((600u, 1200u), c.Fit(2000, 4000));
        Assert.Equal((200u, 300u), c.Fit(200, 300));
    }
    [Fact]
    public void EnforcesAllDeclaredBounds()
    {
        var c = new DeliveryContract(1200, 1200, 500_000);
        Assert.True(c.Pass(1200, 600, 500_000));
        Assert.False(c.Pass(1201, 600, 1));
        Assert.False(c.Pass(1200, 600, 500_001));
        Assert.False(c.Pass(0, 600, 1));
    }
    [Fact]
    public void FreeSideIsRoundedToKeepTheAspectRatio()
    {
        // measured case: 2162x3785 delivered as 913x1600 when rounded down; 914 is within 0.5 px of 913.9
        Assert.Equal((914u, 1600u), new DeliveryContract(1600, 1600, 300_000).Fit(2162, 3785));
        Assert.Equal((1600u, 1600u), new DeliveryContract(1600, 1600, 300_000).Fit(4000, 4000));
    }

    [Fact]
    public void TruncatedJpegIsNeverDeliverable()
    {
        byte[] whole = [0xFF, 0xD8, 0xFF, 0xDA, 0x00, 0x08, 0x12, 0xFF, 0x00, 0x34, 0xFF, 0xD9];
        Assert.Null(JpegCheck.Problem(whole));
        Assert.Contains("ends early", JpegCheck.Problem(whole.AsSpan(0, 9)));
        Assert.Contains("not a JPEG", JpegCheck.Problem([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A]));
        Assert.Contains("no image data", JpegCheck.Problem([0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10]));
    }

    [Fact]
    public void QualityStepsGoFromBestToWorstAndFlagTheLowOnes()
    {
        var steps = DeliveryContract.QualitySteps;
        Assert.Equal(.95f, steps[0]);
        for (int i = 1; i < steps.Length; i++) Assert.True(steps[i] < steps[i - 1]);
        Assert.False(DeliveryContract.IsLowQuality(.45f));
        Assert.True(DeliveryContract.IsLowQuality(.40f));
        Assert.True(DeliveryContract.IsLowQuality(steps[^1]));
    }

    [Fact]
    public void TransparencyIsAnyPixelBelowFullAlpha()
    {
        Assert.False(PixelCheck.HasTransparency([10, 20, 30, 255, 1, 2, 3, 255]));
        Assert.True(PixelCheck.HasTransparency([10, 20, 30, 255, 1, 2, 3, 254]));
        Assert.True(PixelCheck.HasTransparency([0, 0, 0, 0]));
        Assert.Throws<ArgumentException>(() => PixelCheck.HasTransparency([1, 2, 3]));
    }

    [Fact]
    public void ScaleKeepsAspect() => Assert.Equal((1120u, 840u), DeliveryContract.Scale((1600u, 1200u), 0.7));

    [Fact]
    public void RejectsInvalidContract() => Assert.Throws<ArgumentException>(() => new DeliveryContract(0, 500, 1000).Validate());
}
