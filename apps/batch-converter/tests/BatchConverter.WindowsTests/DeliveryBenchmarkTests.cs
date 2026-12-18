using System.Diagnostics;
using System.Security.Cryptography;
using BatchConverter.Core;
using BatchConverter.Windows;
using Xunit;
using Xunit.Abstractions;

namespace BatchConverter.WindowsTests;

/// <summary>
/// Brief 18 gate on synthetic fixtures: 100% of outputs marked PASS meet the contract (independent parser + pixel truth),
/// at least 95% of feasible inputs convert, and originals stay byte-identical.
/// </summary>
public sealed class DeliveryBenchmarkTests(ITestOutputHelper log) : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("delivery-bench-").FullName;
    private string Outputs => Directory.CreateDirectory(Path.Combine(root, "outputs")).FullName;
    public void Dispose() => Directory.Delete(root, recursive: true);

    public static readonly DeliveryContract FitContract = new(1600, 1600, 500_000) { Name = "Fit 1600 / 500 KB / min 500", MinLongestSide = 500 };
    public static readonly DeliveryContract PadContract = new(1000, 1000, 150_000)
    { Name = "Square 1000 white / 150 KB / min 400", Canvas = CanvasMode.Pad, MinLongestSide = 400, NamePattern = "{name}-main" };

    private sealed record Score(int Pass, int Fail, int Infeasible, int Skipped, int PassViolations, int FeasibleNotConverted, int Feasible, List<string> Problems, double MsPerImage);

    private static bool Near(byte[] p, int w, int x, int y, (int R, int G, int B) c, int tolerance = 40)
    {
        int o = (y * w + x) * 4;
        return Math.Abs(p[o + 2] - c.R) <= tolerance && Math.Abs(p[o + 1] - c.G) <= tolerance && Math.Abs(p[o] - c.B) <= tolerance;
    }

    private async Task<Score> RunAsync(DeliveryContract contract, List<Fixture> fixtures, string source)
    {
        string output = DeliveryPaths.CreateOutput(source, Outputs);
        var rows = new List<DeliveryRow>();
        var clock = Stopwatch.StartNew();
        for (int i = 0; i < fixtures.Count; i++)
            rows.Add(await DeliveryRunner.ConvertAsync(fixtures[i].Path, output, i + 1, contract, CancellationToken.None));
        double ms = clock.Elapsed.TotalMilliseconds / fixtures.Count;
        DeliveryManifest.Write(output, contract, rows);

        var problems = new List<string>();
        int passViolations = 0, feasible = 0, notConverted = 0;
        var bg = contract.BackgroundRgb;
        for (int i = 0; i < fixtures.Count; i++)
        {
            var f = fixtures[i];
            var row = rows[i];
            var plan = contract.Plan((uint)f.DisplayWidth, (uint)f.DisplayHeight);
            if (plan.Infeasible is null)
            {
                feasible++;
                if (row.Result != "PASS") { notConverted++; problems.Add($"{Path.GetFileName(f.Path)} feasible but {row.Result}: {string.Join(" | ", row.Reasons ?? [])}"); }
            }
            else if (row.Result == "PASS") { passViolations++; problems.Add($"{Path.GetFileName(f.Path)} should be infeasible but PASSED"); }
            if (row.Result != "PASS")
            {
                if (row.OutputFile is not null || Directory.EnumerateFiles(output, Path.GetFileNameWithoutExtension(f.Path) + "*").Any())
                { passViolations++; problems.Add($"{row.SourceFile}: {row.Result} but an output exists"); }
                continue;
            }

            string outPath = Path.Combine(output, row.OutputFile!);
            byte[] bytes = await File.ReadAllBytesAsync(outPath);
            var violations = contract.Check(JpegInspector.Inspect(bytes), bytes.Length);
            var (px, w, h) = await Fixtures.DecodeAsync(outPath);
            var truth = new List<string>(violations);
            if (contract.Canvas == CanvasMode.Pad ? w != plan.CanvasWidth || h != plan.CanvasHeight : w != row.ContentWidth || h != row.ContentHeight)
                truth.Add($"decoded {w}×{h}, content {row.ContentWidth}×{row.ContentHeight}, canvas {plan.CanvasWidth}×{plan.CanvasHeight}");
            // Content may be reduced (never below the minimum) to meet the byte limit; it is centred on a Pad canvas.
            int cw = row.ContentWidth, ch = row.ContentHeight;
            int ox = contract.Canvas == CanvasMode.Pad ? (w - cw) / 2 : 0, oy = contract.Canvas == CanvasMode.Pad ? (h - ch) / 2 : 0;
            if (Math.Max(cw, ch) < contract.MinLongestSide || cw > plan.ContentWidth || ch > plan.ContentHeight) truth.Add($"content {cw}×{ch} outside allowed range");
            if (Math.Abs((double)cw / ch - (double)f.DisplayWidth / f.DisplayHeight) > 0.02 * f.DisplayWidth / f.DisplayHeight + 2.0 / ch) truth.Add($"aspect ratio changed: {cw}×{ch} from {f.DisplayWidth}×{f.DisplayHeight}");
            if (f.Kind is not (Kind.Noise or Kind.AlphaProduct) && cw >= 16 && ch >= 16)
            {
                // Display orientation: red marker top-left, blue bottom-right of the content.
                // Greyscale fixtures carry the markers as luminance: red 230 → 69, blue 230 → 26 (Rec. 601 weights used by the generator).
                var (red, blue) = f.Kind == Kind.Grayscale ? ((69, 69, 69), (26, 26, 26)) : ((230, 0, 0), (0, 0, 230));
                if (!Near(px, w, ox + cw / 8, oy + ch / 8, red)) truth.Add("top-left marker wrong (orientation or colour)");
                if (!Near(px, w, ox + cw * 7 / 8, oy + ch * 7 / 8, blue)) truth.Add("bottom-right marker wrong (orientation or colour)");
            }
            if (f.Kind == Kind.AlphaProduct)
            {
                if (!Near(px, w, ox + 2, oy + 2, bg, 12)) truth.Add("transparent area is not the background colour");
                if (!Near(px, w, ox + cw / 2, oy + ch / 2, (60, 160, 40))) truth.Add("product colour changed");
            }
            if (contract.Canvas == CanvasMode.Pad)
            {
                if (ox >= 4 && !Near(px, w, ox / 2, h / 2, bg, 12)) truth.Add("left padding is not the background colour");
                if (oy >= 4 && !Near(px, w, w / 2, oy / 2, bg, 12)) truth.Add("top padding is not the background colour");
            }
            if (truth.Count > 0) { passViolations++; problems.Add($"{row.SourceFile} PASS but: {string.Join("; ", truth)}"); }
        }
        return new(rows.Count(r => r.Result == "PASS"), rows.Count(r => r.Result == "FAIL"), rows.Count(r => r.Result == "INFEASIBLE"),
            rows.Count(r => r.Result == "SKIPPED"), passViolations, notConverted, feasible, problems, ms);
    }

    private static Dictionary<string, string> Hashes(IEnumerable<Fixture> fixtures) =>
        fixtures.ToDictionary(f => f.Path, f => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f.Path))));

    [Fact]
    public async Task TwoHundredImagesMeetGateForTwoContracts()
    {
        string source = Directory.CreateDirectory(Path.Combine(root, "source")).FullName;
        var fixtures = await Fixtures.GenerateAsync(source, 200, seed: 1818);
        var before = Hashes(fixtures);
        foreach (var contract in new[] { FitContract, PadContract })
        {
            var s = await RunAsync(contract, fixtures, source);
            string summary = $"{contract.Name}: images={fixtures.Count} pass={s.Pass} fail={s.Fail} infeasible={s.Infeasible} skipped={s.Skipped} " +
                $"passViolations={s.PassViolations} feasibleConverted={s.Feasible - s.FeasibleNotConverted}/{s.Feasible} " +
                $"({100.0 * (s.Feasible - s.FeasibleNotConverted) / Math.Max(1, s.Feasible):F1}%) ms/image={s.MsPerImage:F0}";
            log.WriteLine(summary);
            foreach (var p in s.Problems.Take(30)) log.WriteLine("  " + p);
            Assert.True(s.PassViolations == 0, summary + "\n" + string.Join("\n", s.Problems.Take(30)));
            Assert.True(s.Feasible - s.FeasibleNotConverted >= Math.Ceiling(0.95 * s.Feasible), summary + "\n" + string.Join("\n", s.Problems.Take(30)));
        }
        Assert.Equal(before, Hashes(fixtures));
    }

    [Fact]
    public async Task ImpossibleBudgetFailsHonestlyAndWritesNothing()
    {
        string source = Directory.CreateDirectory(Path.Combine(root, "noise")).FullName;
        var fixtures = (await Fixtures.GenerateAsync(source, 18, seed: 99)).Where(f => f.Kind == Kind.Noise).ToList();
        var impossible = new DeliveryContract(3000, 3000, 40_000) { Name = "Impossible", Canvas = CanvasMode.Pad, MinLongestSide = 800 };
        string output = DeliveryPaths.CreateOutput(source, Outputs);
        foreach (var f in fixtures)
        {
            var row = await DeliveryRunner.ConvertAsync(f.Path, output, 1, impossible, CancellationToken.None);
            Assert.Equal("FAIL", row.Result);
            Assert.Contains("smallest the contract allows", Assert.Single(row.Reasons!), StringComparison.Ordinal);
        }
        Assert.Empty(Directory.EnumerateFileSystemEntries(output));
    }

    [Fact]
    public async Task NameCollisionFailsInsteadOfOverwriting()
    {
        string source = Directory.CreateDirectory(Path.Combine(root, "dupe")).FullName;
        var fixtures = await Fixtures.GenerateAsync(source, 1, seed: 5);
        string output = DeliveryPaths.CreateOutput(source, Outputs);
        var fixed1 = FitContract with { NamePattern = "{name}" };
        Assert.Equal("PASS", (await DeliveryRunner.ConvertAsync(fixtures[0].Path, output, 1, fixed1, CancellationToken.None)).Result);
        byte[] first = await File.ReadAllBytesAsync(Path.Combine(output, "src-000-Photo.jpg"));
        var again = await DeliveryRunner.ConvertAsync(fixtures[0].Path, output, 2, fixed1 with { Background = "#000000" }, CancellationToken.None);
        Assert.Equal("FAIL", again.Result);
        Assert.Contains("already used", again.Reasons![0], StringComparison.Ordinal);
        Assert.Equal(first, await File.ReadAllBytesAsync(Path.Combine(output, "src-000-Photo.jpg")));
    }

    [Fact]
    public async Task CorruptImageIsReportedNotGuessed()
    {
        string source = Directory.CreateDirectory(Path.Combine(root, "corrupt")).FullName;
        string path = Path.Combine(source, "broken.jpg");
        await File.WriteAllBytesAsync(path, [0xFF, 0xD8, 0xFF, 0xE0, 0, 16, 1, 2, 3]);
        var row = await DeliveryRunner.ConvertAsync(path, DeliveryPaths.CreateOutput(source, Outputs), 1, FitContract, CancellationToken.None);
        Assert.Equal("FAIL", row.Result);
        Assert.NotNull(row.SourceSha256);
    }
}
