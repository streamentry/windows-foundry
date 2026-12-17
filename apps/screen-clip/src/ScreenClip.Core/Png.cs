using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace ScreenClip.Core;

/// <summary>Decoded PNG: top-down BGRA pixels plus the chunk types found, in order.</summary>
public sealed record PngImage(byte[] Bgra, int Width, int Height, IReadOnlyList<string> Chunks);

/// <summary>
/// Minimal PNG writer and reader. The writer emits only IHDR, IDAT and IEND (no text, time, colour profile or other
/// metadata chunks), RGB 8-bit. The reader handles 8-bit RGB/RGBA, non-interlaced, all five filters, so exported frames
/// can be decoded and checked independently of the writer's in-memory pixels.
/// </summary>
public static class Png
{
    private static readonly byte[] Signature = [137, 80, 78, 71, 13, 10, 26, 10];
    private static readonly uint[] CrcTable = BuildCrcTable();

    public static byte[] Encode(ReadOnlySpan<byte> bgra, int width, int height)
    {
        if (width <= 0 || height <= 0 || (long)width * height > 100_000_000 || bgra.Length != width * height * 4) throw new ArgumentException("Pixel buffer does not match the image size.");
        int stride = width * 3;
        var raw = new byte[(stride + 1) * height];
        var previous = new byte[stride];
        var current = new byte[stride];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int s = (y * width + x) * 4;
                current[x * 3] = bgra[s + 2]; current[x * 3 + 1] = bgra[s + 1]; current[x * 3 + 2] = bgra[s];
            }
            int row = y * (stride + 1);
            raw[row] = 2; // Up filter: screenshots repeat vertically, so this compresses well and stays simple.
            for (int i = 0; i < stride; i++) raw[row + 1 + i] = (byte)(current[i] - previous[i]);
            (previous, current) = (current, previous);
        }
        using var compressed = new MemoryStream();
        using (var z = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true)) z.Write(raw);

        using var output = new MemoryStream();
        output.Write(Signature);
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8; header[9] = 2; // 8-bit truecolour; compression, filter and interlace methods 0
        WriteChunk(output, "IHDR", header);
        WriteChunk(output, "IDAT", compressed.ToArray());
        WriteChunk(output, "IEND", []);
        return output.ToArray();
    }

    public static PngImage Decode(ReadOnlySpan<byte> data)
    {
        if (data.Length < 8 || !data[..8].SequenceEqual(Signature)) throw new InvalidDataException("Not a PNG file.");
        var chunks = new List<string>();
        using var idat = new MemoryStream();
        int width = 0, height = 0, colourType = -1, pos = 8;
        bool ended = false;
        while (!ended)
        {
            if (pos + 12 > data.Length) throw new InvalidDataException("PNG is truncated.");
            int length = BinaryPrimitives.ReadInt32BigEndian(data[pos..]);
            if (length < 0 || pos + 12 + (long)length > data.Length) throw new InvalidDataException("PNG chunk length is invalid.");
            var typeAndData = data.Slice(pos + 4, 4 + length);
            string type = Encoding.ASCII.GetString(typeAndData[..4]);
            if (Crc(typeAndData) != BinaryPrimitives.ReadUInt32BigEndian(data[(pos + 8 + length)..])) throw new InvalidDataException($"PNG chunk {type} has a bad checksum.");
            var body = typeAndData[4..];
            chunks.Add(type);
            switch (type)
            {
                case "IHDR":
                    if (length != 13) throw new InvalidDataException("PNG header is invalid.");
                    width = BinaryPrimitives.ReadInt32BigEndian(body);
                    height = BinaryPrimitives.ReadInt32BigEndian(body[4..]);
                    colourType = body[9];
                    if (body[8] != 8 || colourType is not (2 or 6) || body[10] != 0 || body[11] != 0 || body[12] != 0) throw new InvalidDataException("Only 8-bit, non-interlaced RGB/RGBA PNG is supported.");
                    if (width <= 0 || height <= 0 || (long)width * height > 100_000_000) throw new InvalidDataException("PNG size is not supported.");
                    break;
                case "IDAT": idat.Write(body); break;
                case "IEND": ended = true; break;
            }
            pos += 12 + length;
        }
        if (colourType < 0) throw new InvalidDataException("PNG header is missing.");
        int bpp = colourType == 6 ? 4 : 3, stride = width * bpp;
        var raw = new byte[(stride + 1) * height];
        idat.Position = 0;
        using (var z = new ZLibStream(idat, CompressionMode.Decompress)) z.ReadExactly(raw);

        var bgra = new byte[width * height * 4];
        var prior = new byte[stride];
        var line = new byte[stride];
        for (int y = 0; y < height; y++)
        {
            int row = y * (stride + 1);
            byte filter = raw[row];
            for (int i = 0; i < stride; i++)
            {
                int a = i >= bpp ? line[i - bpp] : 0, b = prior[i], c = i >= bpp ? prior[i - bpp] : 0;
                int predictor = filter switch
                {
                    0 => 0,
                    1 => a,
                    2 => b,
                    3 => (a + b) / 2,
                    4 => Paeth(a, b, c),
                    _ => throw new InvalidDataException("PNG filter is invalid."),
                };
                line[i] = (byte)(raw[row + 1 + i] + predictor);
            }
            for (int x = 0; x < width; x++)
            {
                int d = (y * width + x) * 4, s = x * bpp;
                bgra[d] = line[s + 2]; bgra[d + 1] = line[s + 1]; bgra[d + 2] = line[s]; bgra[d + 3] = bpp == 4 ? line[s + 3] : (byte)255;
            }
            (prior, line) = (line, prior);
        }
        return new(bgra, width, height, chunks);
    }

    private static int Paeth(int a, int b, int c)
    {
        int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }

    private static void WriteChunk(Stream output, string type, ReadOnlySpan<byte> body)
    {
        Span<byte> four = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(four, body.Length);
        output.Write(four);
        var typed = new byte[4 + body.Length];
        Encoding.ASCII.GetBytes(type, typed);
        body.CopyTo(typed.AsSpan(4));
        output.Write(typed);
        BinaryPrimitives.WriteUInt32BigEndian(four, Crc(typed));
        output.Write(four);
    }

    private static uint Crc(ReadOnlySpan<byte> bytes)
    {
        uint c = 0xFFFFFFFF;
        foreach (byte b in bytes) c = CrcTable[(c ^ b) & 0xFF] ^ (c >> 8);
        return c ^ 0xFFFFFFFF;
    }

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
            table[n] = c;
        }
        return table;
    }
}
