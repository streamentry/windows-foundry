using Deskbar.Win32;
using Xunit;

namespace Deskbar.Tests;

public sealed class Win32LayoutTests
{
    [Fact]
    public void StackScalesHeightsGapsAndPaddingWithDpi()
    {
        var rows = new Layout.Row[] { new(20, 4), new(6, 16), new(10, 0) };
        var at96 = Layout.Stack(rows, 560, 96);
        Assert.Equal(new Layout.Box(24, 24, 512, 20), at96[0]);
        Assert.Equal(new Layout.Box(24, 48, 512, 6), at96[1]);
        Assert.Equal(70, at96[2].Y);
        var at144 = Layout.Stack(rows, 840, 144);
        Assert.Equal(new Layout.Box(36, 36, 768, 30), at144[0]);
        Assert.Equal(105, at144[2].Y);
        Assert.All(Layout.Stack(rows, 10, 96), b => Assert.Equal(0, b.Width)); // never negative
    }

    [Theory]
    [InlineData(200, 0, 0)]
    [InlineData(200, 37.5, 75)]
    [InlineData(200, 100, 200)]
    [InlineData(200, 140, 200)]
    [InlineData(200, -5, 0)]
    [InlineData(-10, 50, 0)]
    public void BarFillStaysInsideTheTrack(int track, double percent, int expected) => Assert.Equal(expected, Layout.Fill(track, percent));

    [Fact]
    public void HighContrastUsesSystemColoursWhateverTheTheme()
    {
        uint System(int i) => (uint)(0x010101 * i);
        foreach (bool light in new[] { true, false })
        {
            var p = Layout.Choose(true, light, 0x123456, System);
            Assert.Equal(new Layout.Palette(System(5), System(8), System(17), System(13)), p);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TextMeetsContrastInBothThemes(bool light)
    {
        var p = Layout.Choose(false, light, 0xC06700, _ => 0);
        Assert.True(Layout.Contrast(p.Text, p.Background) >= 7, $"text contrast {Layout.Contrast(p.Text, p.Background):F1}");
        Assert.Equal(0xC06700u, p.Fill);
    }
}
