namespace BatchConverter.Core;

public sealed record JpegInfo(int Width, int Height, int Components, bool Progressive, bool HasEndMarker,
    bool HasExif, bool HasXmp, bool HasIcc, bool HasIptc, bool HasComment, string? Error);

/// <summary>
/// Reads JPEG structure directly from bytes, independent of the codec that wrote the file, so compliance is
/// verified by a second implementation. Pixels are not decoded.
/// </summary>
public static class JpegInspector
{
    private static readonly byte[] Exif = "Exif\0\0"u8.ToArray();
    private static readonly byte[] Xmp = "http://ns.adobe.com/xap/1.0/\0"u8.ToArray();
    private static readonly byte[] Icc = "ICC_PROFILE\0"u8.ToArray();
    private static readonly byte[] Photoshop = "Photoshop 3.0\0"u8.ToArray();

    public static JpegInfo Inspect(ReadOnlySpan<byte> data)
    {
        int width = 0, height = 0, components = 0;
        bool progressive = false, end = false, exif = false, xmp = false, icc = false, iptc = false, comment = false, frame = false;
        JpegInfo Fail(string error) => new(width, height, components, progressive, end, exif, xmp, icc, iptc, comment, error);

        if (data.Length < 4 || data[0] != 0xFF || data[1] != 0xD8) return Fail("missing start-of-image marker");
        int pos = 2;
        while (pos < data.Length)
        {
            if (data[pos] != 0xFF) return Fail($"expected a marker at byte {pos}");
            while (pos < data.Length && data[pos] == 0xFF) pos++; // fill bytes
            if (pos >= data.Length) return Fail("file ends inside a marker");
            byte marker = data[pos++];
            if (marker == 0xD9) { end = true; break; }
            if (marker is 0x01 or (>= 0xD0 and <= 0xD7)) continue;
            if (pos + 2 > data.Length) return Fail("file ends inside a segment length");
            int length = (data[pos] << 8) | data[pos + 1];
            if (length < 2 || pos + length > data.Length) return Fail($"segment 0x{marker:X2} overruns the file");
            var body = data.Slice(pos + 2, length - 2);
            switch (marker)
            {
                case 0xE1:
                    if (body.StartsWith(Exif)) exif = true;
                    else if (body.StartsWith(Xmp)) xmp = true;
                    break;
                case 0xE2 when body.StartsWith(Icc): icc = true; break;
                case 0xED when body.StartsWith(Photoshop): iptc = true; break;
                case 0xFE: comment = true; break;
                case >= 0xC0 and <= 0xCF when marker is not (0xC4 or 0xC8 or 0xCC):
                    if (frame) return Fail("more than one frame header");
                    if (body.Length < 6) return Fail("frame header too short");
                    frame = true;
                    height = (body[1] << 8) | body[2];
                    width = (body[3] << 8) | body[4];
                    components = body[5];
                    progressive = marker is 0xC2 or 0xC6 or 0xCA or 0xCE;
                    if (marker is not (0xC0 or 0xC1 or 0xC2)) return Fail($"unsupported JPEG process 0x{marker:X2}");
                    if (width == 0 || height == 0) return Fail("frame header has a zero dimension");
                    break;
            }
            pos += length;
            if (marker == 0xDA)
            {
                if (!frame) return Fail("scan before frame header");
                // Skip entropy-coded data: a marker is 0xFF followed by a byte other than 0x00 (stuffing) or RSTn.
                while (pos + 1 < data.Length && !(data[pos] == 0xFF && data[pos + 1] is not (0x00 or (>= 0xD0 and <= 0xD7)) && data[pos + 1] != 0xFF))
                    pos++;
                if (pos + 1 >= data.Length) return Fail("scan data has no end marker");
            }
        }
        if (!frame) return Fail("no frame header");
        return new(width, height, components, progressive, end, exif, xmp, icc, iptc, comment, end ? null : "no end-of-image marker");
    }
}
