using DuplicateFinder.Core;
using Xunit;

namespace DuplicateFinder.Tests;

/// <summary>Visual matching in the audit, with a stand-in decoder: each fixture file holds "seed brighten" as text.</summary>
public sealed class EditedCopyAuditTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "df-edit-" + Guid.NewGuid().ToString("N"));
    private string Incoming => Path.Combine(root, "Import");
    private string Archive => Path.Combine(root, "Archive");

    private void Put(string dir, string name, int seed, int brighten = 0)
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, name), $"{seed} {brighten} {name}");
    }

    private static VisualSignature Sign(string path, CancellationToken _)
    {
        string[] parts = File.ReadAllText(path).Split(' ');
        if (parts[0] == "bad") throw new IOException("Could not decode the image.");
        int seed = int.Parse(parts[0]), brighten = int.Parse(parts[1]);
        var rng = new Random(seed);
        var blobs = Enumerable.Range(0, 12).Select(_ => (X: rng.Next(128), Y: rng.Next(96), R: rng.Next(8, 30), V: rng.Next(256))).ToArray();
        var px = new byte[128 * 96];
        for (int y = 0; y < 96; y++)
            for (int x = 0; x < 128; x++)
            {
                int v = 90;
                foreach (var b in blobs) if ((x - b.X) * (x - b.X) + (y - b.Y) * (y - b.Y) < b.R * b.R) v = b.V;
                px[y * 128 + x] = (byte)Math.Min(255, v * 9 / 10 + brighten);
            }
        return VisualSignature.FromGray(px, 128, 96);
    }

    [Fact]
    public void EditedCopyIsReportedWithItsOriginalAndNewPhotoStaysMissing()
    {
        Put(Path.Combine(Archive, "2024"), "Beach.jpg", seed: 1);
        Put(Path.Combine(Archive, "2024"), "Hills.jpg", seed: 2);
        Put(Incoming, "IMG_1.jpg", seed: 1, brighten: 20); // edited copy of Beach
        Put(Incoming, "IMG_2.jpg", seed: 3);               // a new photo

        var result = ImportAudit.Compare(Incoming, Archive, Sign);

        var edited = result.Rows.Single(r => r.Incoming == "IMG_1.jpg");
        Assert.Equal(ImportAudit.Similar, edited.State);
        Assert.Equal(Path.Combine("2024", "Beach.jpg"), edited.Match);
        Assert.True(edited.Distance <= ImportAudit.SimilarThreshold);
        Assert.Equal(ImportAudit.Missing, result.Rows.Single(r => r.Incoming == "IMG_2.jpg").State);
        Assert.Equal(2, result.ArchiveCompared);
    }

    [Fact]
    public void WithoutADecoderNothingIsGuessed()
    {
        Put(Archive, "Beach.jpg", seed: 1);
        Put(Incoming, "IMG_1.jpg", seed: 1, brighten: 20);
        var result = ImportAudit.Compare(Incoming, Archive);
        Assert.Equal(ImportAudit.Missing, Assert.Single(result.Rows).State);
        Assert.Equal(0, result.ArchiveCompared);
    }

    [Fact]
    public void UndecodablePhotosAreCountedNotHidden()
    {
        Put(Archive, "Beach.jpg", seed: 1);
        Directory.CreateDirectory(Archive);
        File.WriteAllText(Path.Combine(Archive, "Broken.jpg"), "bad archive");
        Directory.CreateDirectory(Incoming);
        File.WriteAllText(Path.Combine(Incoming, "IMG_9.jpg"), "bad import"); // different bytes: no exact match
        var result = ImportAudit.Compare(Incoming, Archive, Sign);
        Assert.Equal(ImportAudit.Missing, Assert.Single(result.Rows).State);
        Assert.Equal(2, result.VisualSkipped);
    }

    public void Dispose() { if (Directory.Exists(root)) Directory.Delete(root, true); }
}
