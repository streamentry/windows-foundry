namespace BatchConverter.Core;

/// <summary>Managed pixel steps on premultiplied BGRA8 buffers, so resizing and compositing are deterministic and testable.</summary>
public static class Pixels
{
    /// <summary>Area-average (box) downscale. Each output pixel is the coverage-weighted mean of the source pixels under it.</summary>
    public static byte[] Downscale(byte[] src, int sw, int sh, int dw, int dh)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(dw, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(dh, 1);
        if (dw > sw || dh > sh) throw new ArgumentException("Upscaling is not supported.");
        if (src.Length != checked(sw * sh * 4)) throw new ArgumentException("Buffer size does not match dimensions.");
        if (dw == sw && dh == sh) return (byte[])src.Clone();

        double sx = (double)sw / dw, sy = (double)sh / dh;
        // Horizontal spans: first source column, weights per covered column.
        var first = new int[dw];
        var weights = new double[dw][];
        for (int x = 0; x < dw; x++)
        {
            double x0 = x * sx, x1 = Math.Min(sw, x0 + sx);
            int a = (int)Math.Floor(x0), b = (int)Math.Ceiling(x1);
            first[x] = a;
            weights[x] = new double[b - a];
            for (int i = a; i < b; i++) weights[x][i - a] = Math.Min(x1, i + 1) - Math.Max(x0, i);
        }
        var acc = new double[dw * 4];
        var dst = new byte[dw * dh * 4];
        for (int y = 0; y < dh; y++)
        {
            Array.Clear(acc);
            double y0 = y * sy, y1 = Math.Min(sh, y0 + sy);
            for (int j = (int)Math.Floor(y0); j < (int)Math.Ceiling(y1); j++)
            {
                double wy = Math.Min(y1, j + 1) - Math.Max(y0, j);
                int rowStart = j * sw * 4;
                for (int x = 0; x < dw; x++)
                {
                    double b = 0, g = 0, r = 0, al = 0;
                    var w = weights[x];
                    int p = rowStart + first[x] * 4;
                    for (int k = 0; k < w.Length; k++, p += 4)
                    {
                        b += src[p] * w[k]; g += src[p + 1] * w[k]; r += src[p + 2] * w[k]; al += src[p + 3] * w[k];
                    }
                    acc[x * 4] += b * wy; acc[x * 4 + 1] += g * wy; acc[x * 4 + 2] += r * wy; acc[x * 4 + 3] += al * wy;
                }
            }
            double area = sx * sy;
            for (int i = 0, o = y * dw * 4; i < dw * 4; i++, o++) dst[o] = (byte)Math.Clamp(Math.Round(acc[i] / area), 0, 255);
        }
        return dst;
    }

    /// <summary>Places premultiplied content on an opaque canvas of the background colour; transparency is flattened onto it.</summary>
    public static byte[] Compose(byte[] content, int cw, int ch, int canvasW, int canvasH, int offsetX, int offsetY, (byte R, byte G, byte B) background)
    {
        if (content.Length != checked(cw * ch * 4)) throw new ArgumentException("Buffer size does not match dimensions.");
        if (offsetX < 0 || offsetY < 0 || offsetX + cw > canvasW || offsetY + ch > canvasH) throw new ArgumentException("Content does not fit the canvas.");
        var canvas = new byte[checked(canvasW * canvasH * 4)];
        for (int i = 0; i < canvas.Length; i += 4)
        {
            canvas[i] = background.B; canvas[i + 1] = background.G; canvas[i + 2] = background.R; canvas[i + 3] = 255;
        }
        for (int y = 0; y < ch; y++)
        {
            int s = y * cw * 4, d = ((offsetY + y) * canvasW + offsetX) * 4;
            for (int x = 0; x < cw; x++, s += 4, d += 4)
            {
                int inv = 255 - content[s + 3];
                canvas[d] = (byte)Math.Min(255, content[s] + (background.B * inv + 127) / 255);
                canvas[d + 1] = (byte)Math.Min(255, content[s + 1] + (background.G * inv + 127) / 255);
                canvas[d + 2] = (byte)Math.Min(255, content[s + 2] + (background.R * inv + 127) / 255);
            }
        }
        return canvas;
    }
}
