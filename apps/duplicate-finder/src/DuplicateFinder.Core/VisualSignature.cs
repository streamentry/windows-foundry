namespace DuplicateFinder.Core;

/// <summary>
/// A finer picture check used only when the 64-bit difference hash finds no match: a 32×32 grey view normalised for
/// brightness and contrast, compared block by block. It recognises lightly cropped copies (it also compares with the
/// archive photo's centred 90%), which the difference hash misses. A match only names a candidate original; whether a
/// file is left out of the copy plan is still decided by capture metadata in <see cref="PhotoReview"/>.
/// </summary>
public sealed class VisualSignature
{
    public const int Grid = 32;
    private const int Block = 4; // 8×8 blocks of 4×4 cells
    private const float Scale = 32f; // cells are stored as sbyte: normalised value × 32, clamped to ±3.97

    /// <summary>
    /// Worst-block distance at or below which two photos count as the same picture. Frozen on 2026-12-16 on the tuning
    /// fixture (seed 7: edited copies at most 0.194, nearest different photo 0.485) before held-out scoring.
    /// </summary>
    public const double Threshold = 0.30;

    private readonly sbyte[] full;
    private readonly sbyte[] center; // the middle 90%, to recognise a lightly cropped copy

    private VisualSignature(sbyte[] full, sbyte[] center) { this.full = full; this.center = center; }

    /// <summary>Builds a signature from 8-bit grey pixels (row-major, <paramref name="width"/>×<paramref name="height"/>).</summary>
    public static VisualSignature FromGray(ReadOnlySpan<byte> gray, int width, int height)
    {
        if (width < Grid || height < Grid || gray.Length < width * height) throw new ArgumentException("Image too small to compare.");
        return new(Sample(gray, width, height, 0, 0, width, height),
                   Sample(gray, width, height, width * 0.05, height * 0.05, width * 0.9, height * 0.9));
    }

    // Area-average into Grid×Grid cells, then normalise to zero mean and unit deviation.
    private static sbyte[] Sample(ReadOnlySpan<byte> gray, int width, int height, double x0, double y0, double w, double h)
    {
        var cells = new float[Grid * Grid];
        for (int gy = 0; gy < Grid; gy++)
            for (int gx = 0; gx < Grid; gx++)
            {
                int left = (int)(x0 + gx * w / Grid), right = Math.Max(left + 1, (int)(x0 + (gx + 1) * w / Grid));
                int top = (int)(y0 + gy * h / Grid), bottom = Math.Max(top + 1, (int)(y0 + (gy + 1) * h / Grid));
                right = Math.Min(right, width);
                bottom = Math.Min(bottom, height);
                long sum = 0;
                for (int y = top; y < bottom; y++)
                    for (int x = left; x < right; x++) sum += gray[y * width + x];
                cells[gy * Grid + gx] = sum / (float)((bottom - top) * (right - left));
            }
        float mean = 0;
        foreach (float c in cells) mean += c;
        mean /= cells.Length;
        float variance = 0;
        foreach (float c in cells) variance += (c - mean) * (c - mean);
        float sd = MathF.Sqrt(variance / cells.Length);
        if (sd < 1f) sd = 1f; // a flat image stays flat instead of amplifying noise
        var result = new sbyte[cells.Length];
        for (int i = 0; i < cells.Length; i++) result[i] = (sbyte)Math.Clamp(MathF.Round((cells[i] - mean) / sd * Scale), -127, 127);
        return result;
    }

    /// <summary>
    /// The largest per-block difference between the two pictures. An edited copy differs a little everywhere; a
    /// different shot of the same scene differs a lot somewhere, so the worst block decides. The incoming photo is
    /// compared with the archived photo and with its centred 90%. Stops early once both exceed <paramref name="limit"/>.
    /// </summary>
    public static double Distance(VisualSignature incoming, VisualSignature archived, double limit = double.MaxValue) =>
        Math.Min(WorstBlock(incoming.full, archived.full, limit), WorstBlock(incoming.full, archived.center, limit));

    private static double WorstBlock(sbyte[] a, sbyte[] b, double limit)
    {
        int worst = 0, stop = limit >= int.MaxValue / 2.0 ? int.MaxValue : (int)Math.Ceiling(limit * Scale * Block * Block);
        for (int by = 0; by < Grid; by += Block)
            for (int bx = 0; bx < Grid; bx += Block)
            {
                int sum = 0;
                for (int y = by; y < by + Block; y++)
                    for (int x = bx; x < bx + Block; x++) sum += Math.Abs(a[y * Grid + x] - b[y * Grid + x]);
                if (sum > worst) worst = sum;
                if (worst > stop) return worst / (double)(Scale * Block * Block);
            }
        return worst / (double)(Scale * Block * Block);
    }
}
