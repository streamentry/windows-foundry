using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;
using DuplicateFinder.Core;
using DuplicateFinder.Windows;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using Xunit;
using Xunit.Abstractions;

namespace DuplicateFinder.WindowsTests;

/// <summary>
/// The edited-copy cases of the Czkawka comparison fixture (Fixtures/make-derivative-fixture.ps1), rebuilt in C# so they
/// run on every check: 200 archive photos and 80 imports with no capture metadata, as after a messenger or an export.
/// </summary>
public sealed class EditedCopyFixtureTests(ITestOutputHelper log) : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("photo-derivative-").FullName;
    public void Dispose() => Directory.Delete(root, true);

    private static readonly string[] Edits = ["resaved", "resized", "brighter", "cropped"];

    /// <summary>Seeds 11 and 13 were the held-out seeds of the branch benchmark; the visual threshold was frozen on seed 7.</summary>
    [Theory]
    [InlineData(11)]
    [InlineData(13)]
    public async Task EditedCopiesAreLinkedToTheirOriginalAndNothingDistinctIsLeftOut(int seed)
    {
        string archive = Directory.CreateDirectory(Path.Combine(root, "Archive")).FullName, import = Directory.CreateDirectory(Path.Combine(root, "PhoneImport")).FullName;
        var names = new Dictionary<int, string>();
        for (int n = 1; n <= 200; n++)
        {
            int year = 2022 + (n - 1) / 70;
            string rel = Path.Combine($"{year}", $"{year}-{(n - 1) % 12 + 1:00}", $"Photo {n}.jpg");
            names[n] = rel;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(archive, rel))!);
            using var bmp = DrawScene(seed * 1000 + n, 0);
            await File.WriteAllBytesAsync(Path.Combine(archive, rel), await Jpeg(bmp, 0.92));
        }

        var pick = new Random(seed);
        var order = Enumerable.Range(1, 200).OrderBy(_ => pick.Next()).ToArray();
        int k = 0, img = 1;
        var truth = new List<(string File, string Label, string? Original)>();
        foreach (string kind in (string[])["exact", .. Edits])
            for (int i = 0; i < 10; i++)
            {
                int n = order[k++];
                string file = $"IMG_{img++:0000}.jpg";
                if (kind == "exact") File.Copy(Path.Combine(archive, names[n]), Path.Combine(import, file));
                else
                {
                    using var source = new Bitmap(Path.Combine(archive, names[n]));
                    using var edited = Edit(source, kind);
                    await File.WriteAllBytesAsync(Path.Combine(import, file), await Jpeg(edited, kind == "resaved" ? 0.6 : 0.88));
                }
                truth.Add((file, kind, names[n]));
            }
        for (int i = 0; i < 15; i++)
        {
            int n = order[k++];
            string file = $"IMG_{img++:0000}.jpg";
            using var bmp = DrawScene(seed * 1000 + n, 1 + i);
            await File.WriteAllBytesAsync(Path.Combine(import, file), await Jpeg(bmp, 0.92));
            truth.Add((file, "burst", names[n]));
        }
        for (int i = 0; i < 15; i++)
        {
            string file = $"IMG_{img++:0000}.jpg";
            using var bmp = DrawScene(seed * 1000 + 5000 + i, 0);
            await File.WriteAllBytesAsync(Path.Combine(import, file), await Jpeg(bmp, 0.92));
            truth.Add((file, "new", null));
        }

        var result = await PhotoAudit.RunAsync(import, archive, PhotoReader.ReadAsync);
        var byName = result.Reviews.ToDictionary(r => r.Incoming);
        foreach (var g in truth.GroupBy(t => t.Label))
            log.WriteLine($"Seed {seed} {g.Key}: " + string.Join(", ", g.GroupBy(t => byName[t.File].Class).Select(x => $"{x.Key} {x.Count()}"))
                + $"; via finer check {g.Count(t => byName[t.File].Reason.Contains("finer picture check", StringComparison.Ordinal))}");

        // Exact copies: all found and left out.
        Assert.All(truth.Where(t => t.Label == "exact"), t => Assert.Equal((PhotoClass.ExactCopy, t.Original), (byName[t.File].Class, byName[t.File].Match)));
        // Every edited copy (40) is linked to its own original. Without capture metadata it is still copied to be safe.
        Assert.All(truth.Where(t => Edits.Contains(t.Label)), t => Assert.Equal((PhotoClass.PossibleEdit, t.Original, true), (byName[t.File].Class, byName[t.File].Match, byName[t.File].CopyByDefault)));
        // No distinct original is left out of the copy plan or called a copy.
        Assert.All(truth.Where(t => t.Label is "burst" or "new"), t =>
        {
            Assert.True(byName[t.File].CopyByDefault);
            Assert.DoesNotContain(byName[t.File].Class, (PhotoClass[])[PhotoClass.ExactCopy, PhotoClass.EditedCopy]);
        });
        // New photos are not linked to anything (measured 15/15 on both seeds; one is allowed for codec differences).
        Assert.True(truth.Count(t => t.Label == "new" && byName[t.File].Class == PhotoClass.Missing) >= 14);
    }

    [Fact]
    public async Task PhotoTaggedAsRotatedMatchesItsUprightExport()
    {
        // Phones store portrait photos sideways with an EXIF orientation tag; edited exports are usually saved upright.
        var scene = new Scene(4242, 640, 480);
        var pixels = PhotoFixtures.Render(scene);
        var upright = new byte[pixels.Length];
        for (int y = 0; y < 640; y++)
            for (int x = 0; x < 480; x++)
                Array.Copy(pixels, ((480 - 1 - x) * 640 + y) * 4, upright, (y * 480 + x) * 4, 4); // 90° clockwise
        string archive = Directory.CreateDirectory(Path.Combine(root, "Archive")).FullName, import = Directory.CreateDirectory(Path.Combine(root, "PhoneImport")).FullName;
        await File.WriteAllBytesAsync(Path.Combine(archive, "IMG_0001.JPG"), await Jpeg(pixels, 640, 480, orientation: 6));
        await File.WriteAllBytesAsync(Path.Combine(import, "export.jpg"), await Jpeg(upright, 480, 640, orientation: null));

        var archived = await PhotoReader.ReadAsync(Path.Combine(archive, "IMG_0001.JPG"), default);
        var exported = await PhotoReader.ReadAsync(Path.Combine(import, "export.jpg"), default);
        Assert.Equal((480, 640), (archived.Width, archived.Height));
        // Before the fix the 8×9 oriented thumbnail was read as 9×8 and the two were 16–25 bits apart.
        Assert.True(PhotoReview.Distance(archived.Signature!.Value, exported.Signature!.Value) <= 2);

        var review = Assert.Single((await PhotoAudit.RunAsync(import, archive, PhotoReader.ReadAsync)).Reviews);
        Assert.Equal((PhotoClass.PossibleEdit, "IMG_0001.JPG"), (review.Class, review.Match));
        Assert.DoesNotContain("finer picture check", review.Reason, StringComparison.Ordinal);
    }

    /// <summary>Same drawing as make-derivative-fixture.ps1: 40 discs on a flat colour; a burst frame moves some of them.</summary>
    private static Bitmap DrawScene(int scene, int moved)
    {
        var rng = new Random(scene);
        var bmp = new Bitmap(640, 480, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.FromArgb(rng.Next(256), rng.Next(256), rng.Next(256)));
        var shift = new Random(scene * 7919 + moved);
        for (int i = 0; i < 40; i++)
        {
            var c = Color.FromArgb(rng.Next(256), rng.Next(256), rng.Next(256));
            int x = rng.Next(-60, 640), y = rng.Next(-60, 480), w = rng.Next(30, 220), h = rng.Next(30, 220);
            if (moved > 0 && i % 10 == moved % 10) { x += shift.Next(-90, 90); y += shift.Next(-70, 70); }
            using var b = new SolidBrush(c);
            g.FillEllipse(b, x, y, w, h);
        }
        return bmp;
    }

    private static Bitmap Edit(Bitmap source, string kind)
    {
        Bitmap output;
        switch (kind)
        {
            case "resized":
                output = new Bitmap(320, 240, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(output)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(source, 0, 0, 320, 240); }
                return output;
            case "cropped": // centred 90%
                output = new Bitmap(576, 432, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(output)) g.DrawImage(source, new Rectangle(0, 0, 576, 432), new Rectangle(32, 24, 576, 432), GraphicsUnit.Pixel);
                return output;
            case "brighter":
                output = new Bitmap(640, 480, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(output))
                using (var attributes = new ImageAttributes())
                {
                    attributes.SetColorMatrix(new ColorMatrix { Matrix40 = 0.08f, Matrix41 = 0.08f, Matrix42 = 0.08f });
                    g.DrawImage(source, new Rectangle(0, 0, 640, 480), 0, 0, 640, 480, GraphicsUnit.Pixel, attributes);
                }
                return output;
            default: // resaved: same pixels, lower JPEG quality
                return new Bitmap(source);
        }
    }

    private static Task<byte[]> Jpeg(Bitmap bmp, double quality)
    {
        var data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var pixels = new byte[bmp.Width * bmp.Height * 4];
        System.Runtime.InteropServices.Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
        bmp.UnlockBits(data);
        return PhotoFixtures.Jpeg(pixels, bmp.Width, bmp.Height, null, quality);
    }

    /// <summary>JPEG with an optional EXIF orientation tag and no other metadata.</summary>
    private static async Task<byte[]> Jpeg(byte[] bgra, int width, int height, ushort? orientation)
    {
        using var stream = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, stream);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, (uint)width, (uint)height, 96, 96, bgra);
        if (orientation is { } o)
            await encoder.BitmapProperties.SetPropertiesAsync(new BitmapPropertySet { ["System.Photo.Orientation"] = new BitmapTypedValue(o, global::Windows.Foundation.PropertyType.UInt16) });
        await encoder.FlushAsync();
        var bytes = new byte[stream.Size];
        stream.Seek(0);
        await stream.ReadAsync(bytes.AsBuffer(), (uint)bytes.Length, InputStreamOptions.None);
        return bytes;
    }
}
