namespace DuplicateFinder.Core;

/// <summary>
/// A small brightness- and contrast-normalized grayscale view of a photo, used to recognize edited copies
/// (re-saved, resized, brightened or lightly cropped) of an archived photo. It is a visual hint only: it never
/// proves two files hold the same picture, and nothing is ever deleted or moved because of it.
/// </summary>
public sealed class VisualSignature
{
    public const int Grid = 32;
    private const int Block = 4; // 8 x 8 blocks of 4 x 4 cells

    private readonly float[] full;
    private readonly float[] center; // the middle 90%, to recognize a lightly cropped copy

    private VisualSignature(float[] full, float[] center) { this.full = full; this.center = center; }

    /// <summary>Builds a signature from 8-bit grayscale pixels (row-major, <paramref name="width"/> x <paramref name="height"/>).</summary>
    public static VisualSignature FromGray(ReadOnlySpan<byte> gray, int width, int height)
    {
        if (width < Grid || height < Grid || gray.Length < width * height) throw new ArgumentException("Image too small to compare.");
        return new(Sample(gray, width, height, 0, 0, width, height),
                   Sample(gray, width, height, width * 0.05, height * 0.05, width * 0.9, height * 0.9));
    }

    // Area-average into Grid x Grid cells, then normalize to zero mean and unit deviation.
    private static float[] Sample(ReadOnlySpan<byte> gray, int width, int height, double x0, double y0, double w, double h)
    {
        var cells = new float[Grid * Grid];
        for (int gy = 0; gy < Grid; gy++)
            for (int gx = 0; gx < Grid; gx++)
            {
                int left = (int)(x0 + gx * w / Grid), right = Math.Max(left + 1, (int)(x0 + (gx + 1) * w / Grid));
                int top = (int)(y0 + gy * h / Grid), bottom = Math.Max(top + 1, (int)(y0 + (gy + 1) * h / Grid));
                long sum = 0;
                for (int y = top; y < bottom && y < height; y++)
                    for (int x = left; x < right && x < width; x++) sum += gray[y * width + x];
                cells[gy * Grid + gx] = sum / (float)((Math.Min(bottom, height) - top) * (Math.Min(right, width) - left));
            }
        float mean = cells.Average();
        float sd = MathF.Sqrt(cells.Select(c => (c - mean) * (c - mean)).Average());
        if (sd < 1f) sd = 1f; // a flat image stays flat instead of amplifying noise
        for (int i = 0; i < cells.Length; i++) cells[i] = (cells[i] - mean) / sd;
        return cells;
    }

    /// <summary>
    /// The largest per-block difference between the two views. An edited copy differs a little everywhere;
    /// a different shot of the same scene differs a lot somewhere, so the worst block is what decides.
    /// The incoming photo is compared with both the archived photo and its centred 90% crop.
    /// </summary>
    public static double Distance(VisualSignature incoming, VisualSignature archived) =>
        Math.Min(WorstBlock(incoming.full, archived.full), WorstBlock(incoming.full, archived.center));

    private static double WorstBlock(float[] a, float[] b)
    {
        double worst = 0;
        for (int by = 0; by < Grid; by += Block)
            for (int bx = 0; bx < Grid; bx += Block)
            {
                double sum = 0;
                for (int y = by; y < by + Block; y++)
                    for (int x = bx; x < bx + Block; x++) sum += Math.Abs(a[y * Grid + x] - b[y * Grid + x]);
                worst = Math.Max(worst, sum / (Block * Block));
            }
        return worst;
    }
}
