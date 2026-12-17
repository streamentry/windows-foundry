using System.IO.Compression;
using System.Runtime.InteropServices.WindowsRuntime;
using ScreenClip.Core;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using Xunit;

namespace ScreenClip.WindowsTests;

/// <summary>
/// The bundle's PNG writer and reader are both ours, so a matching bug in each could hide a leak. Here every exported
/// frame is decoded by the Windows imaging codec (WIC) instead and compared with the masked frame the user reviewed.
/// </summary>
public sealed class IndependentDecodeTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("capsule-wic-").FullName;
    public void Dispose() => Directory.Delete(root, recursive: true);

    [Fact]
    public async Task WindowsDecoderSeesExactlyTheMaskedFramesWithNoSecretPixels()
    {
        var random = new Random(170018);
        var steps = new List<CapsuleStep>();
        for (int i = 0; i < 40; i++)
        {
            int w = random.Next(20, 500), h = random.Next(20, 400);
            var px = new byte[w * h * 4];
            random.NextBytes(px);
            for (int a = 3; a < px.Length; a += 4) px[a] = 255;
            var masks = Enumerable.Range(0, random.Next(1, 4)).Select(_ => new MaskRect(random.Next(0, w - 2), random.Next(0, h - 2), random.Next(2, w), random.Next(2, h))).ToArray();
            steps.Add(new($"Step {i + 1}", px, w, h, masks));
        }
        string path = Path.Combine(root, "bug.zip");
        Assert.Empty(CapsuleBundle.Write(path, new("t", "s", "e", "a", ""), steps, new(), new([])));

        using var zip = ZipFile.OpenRead(path);
        for (int i = 0; i < steps.Count; i++)
        {
            var s = steps[i];
            using var entry = zip.GetEntry(CapsuleBundle.StepFile(i))!.Open();
            using var copy = new MemoryStream();
            await entry.CopyToAsync(copy);
            using var stream = new InMemoryRandomAccessStream();
            await stream.WriteAsync(copy.ToArray().AsBuffer());
            stream.Seek(0);
            var decoder = await BitmapDecoder.CreateAsync(BitmapDecoder.PngDecoderId, stream);
            Assert.Equal((uint)s.Width, decoder.PixelWidth);
            Assert.Equal((uint)s.Height, decoder.PixelHeight);
            var data = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, new BitmapTransform(), ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
            var pixels = data.DetachPixelData();
            Assert.Equal(0, Redaction.Leaks(pixels, s.Width, s.Height, s.Masks));
            Assert.Equal(Redaction.Apply(s.Bgra, s.Width, s.Height, s.Masks), pixels);
        }
    }
}
