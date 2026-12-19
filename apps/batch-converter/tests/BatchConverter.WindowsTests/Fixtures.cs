using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace BatchConverter.WindowsTests;

public enum Kind { Photo, Noise, AlphaProduct, ExifRotated, Tiny, Panorama, Grayscale, OtherFormat, SharpText }

/// <summary>A generated source image and the truth about how it should look once displayed (orientation applied).</summary>
public sealed record Fixture(string Path, Kind Kind, int DisplayWidth, int DisplayHeight, ushort Orientation);

/// <summary>Synthetic images written by the real Windows encoders. No third-party or user images.</summary>
public static class Fixtures
{
    public static async Task<List<Fixture>> GenerateAsync(string folder, int count, int seed)
    {
        var rng = new Random(seed);
        var list = new List<Fixture>();
        for (int i = 0; i < count; i++)
        {
            var kind = (Kind)(i % 9);
            int w, h;
            switch (kind)
            {
                case Kind.Tiny: w = rng.Next(80, 380); h = rng.Next(80, 380); break;
                case Kind.Panorama: (w, h) = rng.Next(2) == 0 ? (rng.Next(3500, 6000), rng.Next(500, 900)) : (rng.Next(500, 800), rng.Next(3000, 4500)); break;
                case Kind.Noise: w = rng.Next(900, 2200); h = rng.Next(700, 1800); break;
                default: w = rng.Next(700, 3600); h = rng.Next(600, 3000); break;
            }
            ushort orientation = kind == Kind.ExifRotated ? new ushort[] { 3, 6, 8 }[rng.Next(3)] : (ushort)1;
            byte[] display = Paint(kind, w, h, rng);
            string ext = kind switch
            {
                Kind.Noise or Kind.AlphaProduct or Kind.Grayscale => ".png",
                Kind.OtherFormat => new[] { ".bmp", ".tif", ".gif" }[rng.Next(3)],
                _ => ".jpg",
            };
            string path = System.IO.Path.Combine(folder, $"src-{i:000}-{kind}{ext}");
            var (stored, sw, sh) = orientation switch
            {
                3 => (Rotate180(display, w, h), w, h),
                6 => (RotateCcw(display, w, h), h, w),
                8 => (RotateCw(display, w, h), h, w),
                _ => (display, w, h),
            };
            await WriteAsync(path, stored, sw, sh, ext, orientation, quality: 0.92);
            list.Add(new(path, kind, w, h, orientation));
        }
        return list;
    }

    /// <summary>Writes one image of a chosen kind and displayed size; the stored pixels are rotated so that
    /// <paramref name="orientation"/> (1, 3, 6 or 8) displays them upright. The extension picks the encoder, not the name.</summary>
    public static async Task<Fixture> CreateAsync(string path, Kind kind, int w, int h, ushort orientation = 1, string? encodeAs = null, int seed = 1)
    {
        byte[] display = Paint(kind, w, h, new Random(seed));
        var (stored, sw, sh) = orientation switch
        {
            3 => (Rotate180(display, w, h), w, h),
            6 => (RotateCcw(display, w, h), h, w),
            8 => (RotateCw(display, w, h), h, w),
            _ => (display, w, h),
        };
        await WriteAsync(path, stored, sw, sh, encodeAs ?? System.IO.Path.GetExtension(path), orientation, quality: 0.92);
        return new(path, kind, w, h, orientation);
    }

    /// <summary>Straight-alpha BGRA. Every image except noise has a red top-left quadrant marker and blue bottom-right.</summary>
    private static byte[] Paint(Kind kind, int w, int h, Random rng)
    {
        var p = new byte[w * h * 4];
        int cx = w / 2, cy = h / 2, r = Math.Min(w, h) * 2 / 5;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int o = (y * w + x) * 4;
                byte b, g, rr, a = 255;
                switch (kind)
                {
                    case Kind.Noise:
                        b = (byte)rng.Next(256); g = (byte)rng.Next(256); rr = (byte)rng.Next(256); break;
                    case Kind.SharpText:
                        bool ink = (x / 3 + y / 7) % 5 == 0 || (y % 40) < 2;
                        b = g = rr = ink ? (byte)20 : (byte)245; break;
                    case Kind.AlphaProduct:
                        long dx = x - cx, dy = y - cy;
                        bool inside = dx * dx + dy * dy <= (long)r * r;
                        (b, g, rr, a) = inside ? ((byte)40, (byte)160, (byte)60, (byte)255) : ((byte)0, (byte)0, (byte)0, (byte)0); break;
                    default:
                        b = (byte)(255 * x / w); g = (byte)(128 + 100 * Math.Sin(y / 37.0)); rr = (byte)(255 * y / h); break;
                }
                if (kind is not (Kind.Noise or Kind.AlphaProduct))
                {
                    if (x < w / 4 && y < h / 4) (b, g, rr) = ((byte)0, (byte)0, (byte)230);
                    else if (x >= w * 3 / 4 && y >= h * 3 / 4) (b, g, rr) = ((byte)230, (byte)0, (byte)0);
                }
                if (kind == Kind.Grayscale) b = g = rr = (byte)((b * 29 + g * 150 + rr * 77) >> 8);
                p[o] = b; p[o + 1] = g; p[o + 2] = rr; p[o + 3] = a;
            }
        return p;
    }

    // Orientation 6 displays the stored image rotated 90° clockwise, so stored = display rotated counter-clockwise.
    private static byte[] RotateCcw(byte[] a, int w, int h) => Map(a, w, h, h, (x, y) => (y, w - 1 - x));
    private static byte[] RotateCw(byte[] a, int w, int h) => Map(a, w, h, h, (x, y) => (h - 1 - y, x));
    private static byte[] Rotate180(byte[] a, int w, int h) => Map(a, w, h, w, (x, y) => (w - 1 - x, h - 1 - y));

    private static byte[] Map(byte[] a, int w, int h, int bw, Func<int, int, (int X, int Y)> to)
    {
        var b = new byte[a.Length];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var (tx, ty) = to(x, y);
                Array.Copy(a, (y * w + x) * 4, b, (ty * bw + tx) * 4, 4);
            }
        return b;
    }

    private static async Task WriteAsync(string path, byte[] bgra, int w, int h, string ext, ushort orientation, double quality)
    {
        var id = ext switch
        {
            ".png" => BitmapEncoder.PngEncoderId,
            ".bmp" => BitmapEncoder.BmpEncoderId,
            ".tif" => BitmapEncoder.TiffEncoderId,
            ".gif" => BitmapEncoder.GifEncoderId,
            _ => BitmapEncoder.JpegEncoderId,
        };
        using var memory = new InMemoryRandomAccessStream();
        var settings = id == BitmapEncoder.JpegEncoderId
            ? new BitmapPropertySet { { "ImageQuality", new BitmapTypedValue((float)quality, global::Windows.Foundation.PropertyType.Single) } }
            : new BitmapPropertySet();
        var encoder = await BitmapEncoder.CreateAsync(id, memory, settings);
        // The WinRT encoder rejects Gray8 input, so greyscale fixtures are greyscale content in an RGB file (not an 8-bit grey file).
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, ext == ".png" ? BitmapAlphaMode.Straight : BitmapAlphaMode.Ignore, (uint)w, (uint)h, 96, 96, bgra);
        if (orientation != 1)
            await encoder.BitmapProperties.SetPropertiesAsync(new BitmapPropertySet
                { { "System.Photo.Orientation", new BitmapTypedValue(orientation, global::Windows.Foundation.PropertyType.UInt16) } });
        await encoder.FlushAsync();
        var bytes = new byte[memory.Size];
        using var reader = new DataReader(memory.GetInputStreamAt(0));
        await reader.LoadAsync((uint)memory.Size);
        reader.ReadBytes(bytes);
        await File.WriteAllBytesAsync(path, bytes);
    }

    /// <summary>Decodes an output JPEG to BGRA with the Windows decoder, for pixel truth checks.</summary>
    public static async Task<(byte[] Pixels, int Width, int Height)> DecodeAsync(string path)
    {
        using var stream = new InMemoryRandomAccessStream();
        using (var writer = new DataWriter(stream.GetOutputStreamAt(0)))
        {
            writer.WriteBytes(await File.ReadAllBytesAsync(path));
            await writer.StoreAsync();
            writer.DetachStream();
        }
        stream.Seek(0);
        var decoder = await BitmapDecoder.CreateAsync(stream);
        var data = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, new BitmapTransform(),
            ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
        return (data.DetachPixelData(), (int)decoder.PixelWidth, (int)decoder.PixelHeight);
    }
}
