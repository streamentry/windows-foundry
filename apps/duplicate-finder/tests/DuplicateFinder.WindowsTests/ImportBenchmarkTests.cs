using System.Globalization;
using DuplicateFinder.Core;
using DuplicateFinder.Windows;
using Xunit;
using Xunit.Abstractions;

namespace DuplicateFinder.WindowsTests;

public sealed class ImportBenchmarkTests(ITestOutputHelper log) : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("photo-import-").FullName;
    public void Dispose() => Directory.Delete(root, true);

    private enum Truth { Exact, Edit, EditNoMetadata, Burst, BurstSameSecond, New, RawPartner, UnrelatedRaw }

    /// <summary>
    /// Brief 08 benchmark, synthetic: an archive of 120 photos (nested year folders) and an import of 240 labelled
    /// items. Gates: every exact copy byte-verified; zero distinct originals (burst frames, new photos, RAW partners)
    /// left out of the copy plan; ≥95% precision for edits left out; copying the plan verifies every copy and changes
    /// nothing in the import or the existing archive.
    /// </summary>
    [Theory]
    [InlineData(80008)]
    [InlineData(81818)]
    public async Task LabelledImportIsClassifiedAndCopiedWithoutLosingOriginals(int seed)
    {
        var random = new Random(seed);
        string archive = Directory.CreateDirectory(Path.Combine(root, "archive")).FullName, import = Directory.CreateDirectory(Path.Combine(root, "import")).FullName;
        var scenes = Enumerable.Range(0, 120).Select(i => new Scene(seed + i, random.Next(2) == 0 ? 640 : 480, 0)).Select(s => s with { Height = s.Width == 640 ? 480 : 640 }).ToArray();
        var captures = scenes.Select((s, i) => new Capture(new DateTime(2024, 1, 1).AddMinutes(i * 37 + random.Next(30)).ToString("yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture), random.Next(100, 999).ToString(CultureInfo.InvariantCulture))).ToArray();
        for (int i = 0; i < scenes.Length; i++)
        {
            string year = Directory.CreateDirectory(Path.Combine(archive, (2019 + i % 5).ToString(CultureInfo.InvariantCulture))).FullName;
            await File.WriteAllBytesAsync(Path.Combine(year, $"IMG_{i:0000}.JPG"), await PhotoFixtures.Jpeg(PhotoFixtures.Render(scenes[i]), scenes[i].Width, scenes[i].Height, captures[i]));
        }

        var truth = new Dictionary<string, Truth>();
        async Task Add(string name, Truth kind, byte[] bytes) { await File.WriteAllBytesAsync(Path.Combine(import, name), bytes); truth[name] = kind; }
        for (int n = 0; n < 240; n++)
        {
            int i = random.Next(scenes.Length);
            var s = scenes[i];
            var c = captures[i];
            switch (n % 8)
            {
                case 0: // exact copy under a new name
                    var original = Directory.EnumerateFiles(archive, $"IMG_{i:0000}.JPG", SearchOption.AllDirectories).Single();
                    await Add($"copy_{n:000}.jpg", Truth.Exact, await File.ReadAllBytesAsync(original)); break;
                case 1: // edit: re-saved at another quality, brightened, or resized; metadata kept
                    int edit = random.Next(3);
                    double scale = edit == 2 ? 0.6 : 1;
                    var pixels = PhotoFixtures.Render(s, brightness: edit == 1 ? 14 : 0, scale: scale);
                    await Add($"edit_{n:000}.jpg", Truth.Edit, await PhotoFixtures.Jpeg(pixels, (int)Math.Round(s.Width * scale), (int)Math.Round(s.Height * scale), c, edit == 0 ? 0.7 : 0.9)); break;
                case 2: // edit with metadata stripped (e.g. sent through a messenger)
                    await Add($"shared_{n:000}.jpg", Truth.EditNoMetadata, await PhotoFixtures.Jpeg(PhotoFixtures.Render(s), s.Width, s.Height, null, 0.75)); break;
                case 3: // burst frame: moved a little, a moment later
                    var later = DateTime.ParseExact(c.Time, "yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture).AddSeconds(1).ToString("yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture);
                    await Add($"burst_{n:000}.jpg", Truth.Burst, await PhotoFixtures.Jpeg(PhotoFixtures.Render(s, shift: random.Next(3, 9), noiseSeed: n), s.Width, s.Height, c with { Time = later, SubSecond = "050" })); break;
                case 4: // burst frame in the same second, different sub-second
                    await Add($"burst2_{n:000}.jpg", Truth.BurstSameSecond, await PhotoFixtures.Jpeg(PhotoFixtures.Render(s, shift: random.Next(2, 6), noiseSeed: n), s.Width, s.Height, c with { SubSecond = (int.Parse(c.SubSecond!, CultureInfo.InvariantCulture) + 1 + random.Next(60)).ToString(CultureInfo.InvariantCulture) })); break;
                case 5: // a new photo
                    var fresh = new Scene(seed * 7 + n);
                    await Add($"new_{n:000}.jpg", Truth.New, await PhotoFixtures.Jpeg(PhotoFixtures.Render(fresh), fresh.Width, fresh.Height, new($"2025:08:{1 + n % 28:00} 12:00:00", "123"))); break;
                case 6: // RAW partner of an archived JPEG (no RAW codec: opaque bytes)
                    var raw = new byte[200_000 + n];
                    random.NextBytes(raw);
                    if (!truth.ContainsKey($"IMG_{i:0000}.DNG")) await Add($"IMG_{i:0000}.DNG", Truth.RawPartner, raw); break;
                default: // unrelated RAW
                    var other = new byte[180_000 + n];
                    random.NextBytes(other);
                    await Add($"DSC_{n:0000}.NEF", Truth.UnrelatedRaw, other); break;
            }
        }

        var importHashes = Directory.GetFiles(import).ToDictionary(f => f, PhotoAudit.Sha256);
        var archiveHashes = Directory.GetFiles(archive, "*", SearchOption.AllDirectories).ToDictionary(f => f, PhotoAudit.Sha256);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var result = await PhotoAudit.RunAsync(import, archive, PhotoReader.ReadAsync);
        double seconds = clock.Elapsed.TotalSeconds;

        var byName = result.Reviews.ToDictionary(r => r.Incoming);
        Assert.Equal(truth.Count, byName.Count);
        var confusion = truth.GroupBy(t => t.Value).OrderBy(g => g.Key).Select(g => $"{g.Key}: " + string.Join(", ", g.GroupBy(t => byName[t.Key].Class).Select(x => $"{x.Key} {x.Count()}")));
        log.WriteLine($"Seed {seed}: archive {result.ArchiveFiles} photos, import {truth.Count} items, audit {seconds:0.0} s.");
        foreach (var line in confusion) log.WriteLine("  " + line);

        bool Original(Truth t) => t is Truth.Burst or Truth.BurstSameSecond or Truth.New or Truth.RawPartner or Truth.UnrelatedRaw;
        var leftOut = truth.Where(t => !byName[t.Key].CopyByDefault).ToArray();
        var originalsLeftOut = leftOut.Where(t => Original(t.Value)).Select(t => $"{t.Key} ({t.Value}) as {byName[t.Key].Class}: {byName[t.Key].Reason}").ToArray();
        int exactFound = truth.Count(t => t.Value == Truth.Exact && byName[t.Key].Class == PhotoClass.ExactCopy);
        var editsLeftOut = truth.Where(t => byName[t.Key].Class == PhotoClass.EditedCopy).ToArray();
        int editPrecisionHits = editsLeftOut.Count(t => t.Value == Truth.Edit);
        int editsTotal = truth.Count(t => t.Value == Truth.Edit);
        log.WriteLine($"  exact found {exactFound}/{truth.Count(t => t.Value == Truth.Exact)}; edits left out {editsLeftOut.Length} (correct {editPrecisionHits}); edit recall {editPrecisionHits}/{editsTotal}; distinct originals left out: {originalsLeftOut.Length}");
        foreach (var o in originalsLeftOut) log.WriteLine("    LEFT OUT: " + o);

        Assert.Equal(truth.Count(t => t.Value == Truth.Exact), exactFound);
        Assert.All(truth.Where(t => t.Value != Truth.Exact), t => Assert.NotEqual(PhotoClass.ExactCopy, byName[t.Key].Class));
        Assert.Empty(originalsLeftOut);
        Assert.True(editsLeftOut.Length == 0 || editPrecisionHits >= 0.95 * editsLeftOut.Length, $"edit precision {editPrecisionHits}/{editsLeftOut.Length}");

        // Copy the plan and check it.
        var plan = result.Reviews.Where(r => r.CopyByDefault).Select(r => (Path.Combine(import, r.Incoming), r.Class)).ToArray();
        string destination = Path.Combine(archive, "Imported");
        var copies = CopyPlan.Execute(plan, destination).Results;
        Assert.All(copies, c => Assert.StartsWith("copied and verified", c.Result));
        Assert.All(copies, c => Assert.True(PhotoAudit.SameBytes(c.Source, c.Destination!)));
        Assert.All(importHashes, h => Assert.Equal(h.Value, PhotoAudit.Sha256(h.Key)));
        Assert.All(archiveHashes, h => Assert.Equal(h.Value, PhotoAudit.Sha256(h.Key)));
        Assert.Equal(plan.Length + 1, Directory.GetFiles(destination).Length); // copies + manifest
        log.WriteLine($"  copied {copies.Count} files, all verified; import and archive unchanged.");
    }
}
