using System.IO.Compression;
using System.Text;
using ScreenClip.Core;
using Xunit;

namespace ScreenClip.Tests;

public sealed class CapsuleTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("capsule-tests-").FullName;
    public void Dispose() => Directory.Delete(root, recursive: true);

    private static readonly Report SampleReport = new("Save button does nothing", "1. Open a file\n2. Press Save", "File is saved", "Nothing happens", "");
    private static readonly PrivacyTerms Privacy = new([("Windows user name", "dana.k"), ("computer name", "QA-LAPTOP-7"), ("profile folder", @"C:\Users\dana.k")]);

    private static byte[] Noise(int w, int h, int seed)
    {
        var random = new Random(seed);
        var px = new byte[w * h * 4];
        random.NextBytes(px);
        for (int i = 3; i < px.Length; i += 4) px[i] = 255;
        return px;
    }

    [Fact]
    public void PngRoundTripsExactlyAndWritesOnlyEssentialChunks()
    {
        var px = Noise(37, 23, 1);
        var image = Png.Decode(Png.Encode(px, 37, 23));
        Assert.Equal(["IHDR", "IDAT", "IEND"], image.Chunks);
        Assert.Equal((37, 23), (image.Width, image.Height));
        Assert.Equal(px, image.Bgra);
    }

    [Fact]
    public void PngReaderRejectsCorruptionInsteadOfReturningPixels()
    {
        var bytes = Png.Encode(Noise(8, 8, 2), 8, 8);
        bytes[^20] ^= 0xFF; // inside IDAT: checksum no longer matches
        Assert.Throws<InvalidDataException>(() => Png.Decode(bytes));
        Assert.Throws<InvalidDataException>(() => Png.Decode(bytes.AsSpan(0, 30)));
    }

    [Fact]
    public void MasksAreClampedParsedAndBurntIn()
    {
        Assert.Equal(new MaskRect(40, 120, 300, 24), MaskRect.Parse(" 40, 120,300 ,24"));
        Assert.Throws<FormatException>(() => MaskRect.Parse("40,120,300"));
        Assert.Throws<FormatException>(() => MaskRect.Parse("40,120,0,24"));
        Assert.Throws<FormatException>(() => MaskRect.Parse("-1,0,5,5"));

        var px = Noise(20, 10, 3);
        var masked = Redaction.Apply(px, 20, 10, [new(15, 5, 50, 50)]);
        Assert.Equal(0, Redaction.Leaks(masked, 20, 10, [new(15, 5, 5, 5)]));
        Assert.Equal(px[..(20 * 4 * 5)], masked[..(20 * 4 * 5)]); // rows above the mask untouched
        Assert.True(Redaction.Leaks(px, 20, 10, [new(15, 5, 5, 5)]) > 0);
        Assert.Throws<ArgumentException>(() => Redaction.Apply(px, 20, 10, [new(25, 0, 5, 5)]));
    }

    [Fact]
    public void BlankFramesAreRecognised()
    {
        var white = Enumerable.Repeat((byte)255, 40).ToArray();
        Assert.True(Frames.LooksBlank(white));
        white[5] = 0;
        Assert.False(Frames.LooksBlank(white));
    }

    [Fact]
    public void BundleContainsOnlyReviewedFramesReportAndChosenEnvironment()
    {
        var steps = new[]
        {
            new CapsuleStep("Open the file dialog", Noise(64, 48, 4), 64, 48, [new(10, 10, 20, 8)]),
            new CapsuleStep("Press Save; nothing happens\n<b>not html</b>", Noise(32, 32, 5), 32, 32, []),
        };
        string path = Path.Combine(root, "bug.zip");
        Assert.Empty(CapsuleBundle.Write(path, SampleReport, steps, new("Contoso Editor", "2.4.1", null), Privacy));

        using var zip = ZipFile.OpenRead(path);
        Assert.Equal(["metadata.json", "report.md", "steps/step-01.png", "steps/step-02.png"], zip.Entries.Select(e => e.FullName).Order(StringComparer.Ordinal));
        Assert.All(zip.Entries, e => Assert.Equal(1980, e.LastWriteTime.Year));
        string report = Read(zip, "report.md"), metadata = Read(zip, "metadata.json");
        Assert.Contains("![Step 1](steps/step-01.png) (1 masked region)", report);
        Assert.Contains("        <b>not html</b>", report); // captions stay literal (indented code block)
        Assert.Contains("    Application version: 2.4.1", report);
        Assert.DoesNotContain("Windows version", report);
        Assert.Contains("\"masks\": [\n        \"10,10,20,8\"", metadata.Replace("\r\n", "\n"));
        Assert.DoesNotContain("windowsVersion", metadata);

        var decoded = Png.Decode(ReadBytes(zip, "steps/step-01.png"));
        Assert.Equal(0, Redaction.Leaks(decoded.Bgra, 64, 48, steps[0].Masks));
        Assert.Equal(Redaction.Apply(steps[0].Bgra, 64, 48, steps[0].Masks), decoded.Bgra);
    }

    [Fact]
    public void PrivacyTermsInTextBlockExportAndNothingIsWritten()
    {
        var steps = new[] { new CapsuleStep(@"Open C:\Users\DANA.K\report.docx", Noise(8, 8, 6), 8, 8, []) };
        string path = Path.Combine(root, "bug.zip");
        var problems = CapsuleBundle.Write(path, SampleReport with { Environment = "Machine QA-LAPTOP-7" }, steps, new(), Privacy);
        Assert.Contains("Environment contains your computer name.", problems);
        Assert.Contains("Step 1 caption contains your Windows user name.", problems);
        Assert.Contains("Step 1 caption contains your profile folder.", problems);
        Assert.Empty(Directory.GetFiles(root));

        // Too-short values are not checked (they would match ordinary words) rather than blocking every export.
        Assert.Empty(CapsuleBundle.PrivacyFindings(SampleReport, steps, new(), new([("Windows user name", "al")])));
    }

    [Fact]
    public void ExistingFileIsNeverOverwrittenAndNoPartialFileRemains()
    {
        string path = Path.Combine(root, "bug.zip");
        File.WriteAllText(path, "keep");
        var steps = new[] { new CapsuleStep("Step", Noise(8, 8, 7), 8, 8, []) };
        Assert.Throws<IOException>(() => CapsuleBundle.Write(path, SampleReport, steps, new(), Privacy));
        Assert.Equal("keep", File.ReadAllText(path));
        Assert.Single(Directory.GetFiles(root));
    }

    [Fact]
    public void VerifyDetectsATamperedFrameExtraEntryAndTextLeak()
    {
        var steps = new[] { new CapsuleStep("Step", Noise(16, 16, 8), 16, 16, [new(0, 0, 8, 8)]) };
        string path = Path.Combine(root, "bug.zip");
        Assert.Empty(CapsuleBundle.Write(path, SampleReport, steps, new(), Privacy));
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Update))
        {
            zip.GetEntry("steps/step-01.png")!.Delete();
            using (var s = zip.CreateEntry("steps/step-01.png").Open()) s.Write(Png.Encode(steps[0].Bgra, 16, 16)); // unmasked original
            using (var s = zip.CreateEntry("notes.txt").Open()) s.Write(Encoding.Unicode.GetBytes("by QA-LAPTOP-7"));
        }
        var problems = CapsuleBundle.Verify(path, steps, Privacy);
        Assert.Contains(problems, p => p.Contains("not exactly", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("pixels under masks are not black", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("does not match the reviewed frame", StringComparison.Ordinal));
        Assert.Contains("notes.txt contains your computer name.", problems);
    }

    /// <summary>
    /// Benchmark gate from brief 17: zero seeded sensitive pixels in masked exported regions. 100 synthetic frames with
    /// "secrets" (saturated pixels) planted under 1–4 masks each, exported, then decoded from the ZIP by this test.
    /// </summary>
    [Fact]
    public void HundredSeededFramesExportWithZeroSensitivePixelsUnderMasks()
    {
        var random = new Random(170017);
        var steps = new List<CapsuleStep>();
        long secretPixels = 0;
        for (int i = 0; i < 100; i++)
        {
            int w = random.Next(40, 400), h = random.Next(30, 300);
            var px = Noise(w, h, 1000 + i);
            var masks = new List<MaskRect>();
            for (int m = random.Next(1, 5); m > 0; m--)
            {
                // Some masks extend past the frame edge: the visible part must still be covered.
                var mask = new MaskRect(random.Next(0, w - 4), random.Next(0, h - 4), random.Next(4, w), random.Next(4, h));
                masks.Add(mask);
                var inside = mask.Within(w, h)!.Value;
                for (int y = inside.Y; y < inside.Y + inside.Height; y++)
                    for (int x = inside.X; x < inside.X + inside.Width; x++)
                    { int o = (y * w + x) * 4; px[o] = 0; px[o + 1] = 255; px[o + 2] = 255; secretPixels++; }
            }
            steps.Add(new($"Step {i + 1}", px, w, h, masks));
        }
        string path = Path.Combine(root, "benchmark.zip");
        Assert.Empty(CapsuleBundle.Write(path, SampleReport, steps.Take(50).ToArray(), new(), Privacy));
        string second = Path.Combine(root, "benchmark-2.zip");
        Assert.Empty(CapsuleBundle.Write(second, SampleReport, steps.Skip(50).ToArray(), new(), Privacy));

        long leaked = 0;
        foreach (var (file, offset) in new[] { (path, 0), (second, 50) })
        {
            using var zip = ZipFile.OpenRead(file);
            for (int i = 0; i < 50; i++)
            {
                var s = steps[offset + i];
                var image = Png.Decode(ReadBytes(zip, CapsuleBundle.StepFile(i)));
                leaked += Redaction.Leaks(image.Bgra, image.Width, image.Height, s.Masks);
            }
        }
        Assert.True(secretPixels > 100_000, $"benchmark too small: {secretPixels}");
        Assert.Equal(0, leaked);
    }

    private static byte[] ReadBytes(ZipArchive zip, string name)
    {
        using var s = zip.GetEntry(name)!.Open();
        using var m = new MemoryStream();
        s.CopyTo(m);
        return m.ToArray();
    }

    private static string Read(ZipArchive zip, string name) => Encoding.UTF8.GetString(ReadBytes(zip, name));
}
