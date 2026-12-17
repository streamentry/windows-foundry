using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace DuplicateFinder.WindowsTests;

/// <summary>A synthetic "photo": gradient sky, coloured shapes and sensor noise, reproducible from its seed.</summary>
public sealed record Scene(int Seed, int Width = 640, int Height = 480);

public sealed record Capture(string Time, string? SubSecond, string Make = "Contoso", string Model = "Phone 12");

public static class PhotoFixtures
{
    /// <summary>Renders the scene; <paramref name="shift"/> moves the shapes (a burst frame), brightness adds to every channel.</summary>
    public static byte[] Render(Scene scene, int shift = 0, int noiseSeed = 0, int brightness = 0, double scale = 1)
    {
        var random = new Random(scene.Seed);
        int w = (int)Math.Round(scene.Width * scale), h = (int)Math.Round(scene.Height * scale);
        using var bitmap = new Bitmap(scene.Width, scene.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color Pick() => Color.FromArgb(random.Next(30, 230), random.Next(30, 230), random.Next(30, 230));
            using (var sky = new LinearGradientBrush(new Point(0, 0), new Point(0, scene.Height), Pick(), Pick())) g.FillRectangle(sky, 0, 0, scene.Width, scene.Height);
            for (int i = random.Next(5, 10); i > 0; i--)
            {
                using var brush = new SolidBrush(Pick());
                int x = random.Next(-60, scene.Width - 40) + shift, y = random.Next(-60, scene.Height - 40) + shift / 2;
                int sw = random.Next(60, 260), sh = random.Next(60, 260);
                if (random.Next(2) == 0) g.FillEllipse(brush, x, y, sw, sh); else g.FillRectangle(brush, x, y, sw, sh);
            }
        }
        var noise = new Random(scene.Seed * 31 + noiseSeed);
        var data = bitmap.LockBits(new Rectangle(0, 0, scene.Width, scene.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var pixels = new byte[scene.Width * scene.Height * 4];
        System.Runtime.InteropServices.Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
        bitmap.UnlockBits(data);
        for (int i = 0; i < pixels.Length; i += 4)
            for (int c = 0; c < 3; c++) pixels[i + c] = (byte)Math.Clamp(pixels[i + c] + brightness + noise.Next(-6, 7), 0, 255);
        if (scale == 1) return pixels;
        // Area-average downscale for "resized" edits.
        var small = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int x0 = (int)(x / scale), y0 = (int)(y / scale), x1 = Math.Max(x0 + 1, (int)((x + 1) / scale)), y1 = Math.Max(y0 + 1, (int)((y + 1) / scale));
                for (int c = 0; c < 4; c++)
                {
                    int sum = 0, n = 0;
                    for (int yy = y0; yy < y1 && yy < scene.Height; yy++) for (int xx = x0; xx < x1 && xx < scene.Width; xx++) { sum += pixels[(yy * scene.Width + xx) * 4 + c]; n++; }
                    small[(y * w + x) * 4 + c] = (byte)(sum / Math.Max(1, n));
                }
            }
        return small;
    }

    /// <summary>JPEG through the Windows encoder, with EXIF capture time, sub-second and camera when given.</summary>
    public static async Task<byte[]> Jpeg(byte[] bgra, int width, int height, Capture? capture, double quality = 0.9)
    {
        using var stream = new InMemoryRandomAccessStream();
        var options = new BitmapPropertySet { ["ImageQuality"] = new BitmapTypedValue(quality, global::Windows.Foundation.PropertyType.Single) };
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, stream, options);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, (uint)width, (uint)height, 96, 96, bgra);
        if (capture is not null)
        {
            var props = new BitmapPropertySet
            {
                ["/app1/ifd/exif/{ushort=36867}"] = new BitmapTypedValue(capture.Time, global::Windows.Foundation.PropertyType.String),
                ["System.Photo.CameraManufacturer"] = new BitmapTypedValue(capture.Make, global::Windows.Foundation.PropertyType.String),
                ["System.Photo.CameraModel"] = new BitmapTypedValue(capture.Model, global::Windows.Foundation.PropertyType.String),
            };
            if (capture.SubSecond is not null) props["/app1/ifd/exif/{ushort=37521}"] = new BitmapTypedValue(capture.SubSecond, global::Windows.Foundation.PropertyType.String);
            await encoder.BitmapProperties.SetPropertiesAsync(props);
        }
        await encoder.FlushAsync();
        var bytes = new byte[stream.Size];
        stream.Seek(0);
        await stream.ReadAsync(bytes.AsBuffer(), (uint)bytes.Length, InputStreamOptions.None);
        return bytes;
    }
}
