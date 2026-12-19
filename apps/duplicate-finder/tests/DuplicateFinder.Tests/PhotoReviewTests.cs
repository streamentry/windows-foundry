using DuplicateFinder.Core;
using Xunit;

namespace DuplicateFinder.Tests;

public sealed class PhotoReviewTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("photo-review-").FullName;
    public void Dispose() => Directory.Delete(root, true);

    private const ulong Picture = 0xF0F0_A5A5_3C3C_0FF0;
    private static PhotoFacts Photo(string path, long length = 100, string? time = "2024:05:01 10:00:00", string? sub = "120", int w = 640, int h = 480, ulong? sig = Picture, string? camera = "Contoso Phone 12")
        => new(path, length, time, sub, camera, w, h, sig);

    private static IReadOnlyList<Review> Run(PhotoFacts[] incoming, PhotoFacts[] archive, Func<string, string>? hash = null, Func<string, string, bool>? same = null)
        => PhotoReview.Classify(incoming, archive, hash ?? (p => p), same ?? ((_, _) => false));

    [Fact]
    public void ExactNeedsMatchingHashAndBytes()
    {
        var archive = new[] { Photo(@"a\IMG_1.JPG") };
        var exact = Run([Photo(@"i\x.jpg")], archive, hash: _ => "same", same: (_, _) => true);
        Assert.Equal((PhotoClass.ExactCopy, false), (exact[0].Class, exact[0].CopyByDefault));
        // Same hash but the byte comparison disagrees: not treated as a copy.
        var differs = Run([Photo(@"i\x.jpg", sig: 1)], archive, hash: _ => "same", same: (_, _) => false);
        Assert.NotEqual(PhotoClass.ExactCopy, differs[0].Class);
        Assert.True(differs[0].CopyByDefault);
    }

    [Fact]
    public void SamePictureSameInstantIsAnEditAndLeftOut()
    {
        var r = Run([Photo(@"i\edit.jpg", length: 90, sig: Picture ^ 0b111)], [Photo(@"a\IMG_1.JPG")]);
        Assert.Equal((PhotoClass.EditedCopy, false), (r[0].Class, r[0].CopyByDefault));
        var resized = Run([Photo(@"i\small.jpg", length: 50, sub: null, w: 320, h: 240)], [Photo(@"a\IMG_1.JPG", sub: null)]);
        Assert.Equal(PhotoClass.EditedCopy, resized[0].Class);
    }

    [Theory]
    [InlineData("2024:05:01 10:00:01", "120")] // a second later
    [InlineData("2024:05:01 10:00:00", "121")] // same second, different sub-second
    public void BurstFramesAreSeparateOriginalsAndCopied(string time, string sub)
    {
        var r = Run([Photo(@"i\burst.jpg", length: 101, time: time, sub: sub)], [Photo(@"a\IMG_1.JPG")]);
        Assert.Equal((PhotoClass.SimilarShot, true), (r[0].Class, r[0].CopyByDefault));
    }

    [Fact]
    public void WhenABurstCannotBeRuledOutThePhotoIsCopied()
    {
        // Same second, no sub-second on either, same size: could be a re-save or a burst frame.
        var noSub = Run([Photo(@"i\a.jpg", length: 101, sub: null)], [Photo(@"a\IMG_1.JPG", sub: null)]);
        Assert.Equal((PhotoClass.PossibleEdit, true), (noSub[0].Class, noSub[0].CopyByDefault));
        // Metadata stripped.
        var stripped = Run([Photo(@"i\b.jpg", length: 101, time: null, sub: null, camera: null)], [Photo(@"a\IMG_1.JPG")]);
        Assert.Equal((PhotoClass.PossibleEdit, true), (stripped[0].Class, stripped[0].CopyByDefault));
        // Different camera at the same instant (two people photographing the same scene).
        var otherCamera = Run([Photo(@"i\c.jpg", length: 101, camera: "Fabrikam X")], [Photo(@"a\IMG_1.JPG")]);
        Assert.Equal((PhotoClass.SimilarShot, true), (otherCamera[0].Class, otherCamera[0].CopyByDefault));
    }

    [Fact]
    public void DifferentPictureOrShapeIsMissingAndCopied()
    {
        var different = Run([Photo(@"i\a.jpg", length: 101, sig: ~Picture)], [Photo(@"a\IMG_1.JPG")]);
        Assert.Equal((PhotoClass.Missing, true), (different[0].Class, different[0].CopyByDefault));
        var portrait = Run([Photo(@"i\b.jpg", length: 101, w: 480, h: 640)], [Photo(@"a\IMG_1.JPG")]);
        Assert.Equal(PhotoClass.Missing, portrait[0].Class);
        var undecoded = Run([Photo(@"i\c.heic", length: 101, sig: null, w: 0, h: 0)], [Photo(@"a\IMG_1.JPG")]);
        Assert.Equal((PhotoClass.Missing, true), (undecoded[0].Class, undecoded[0].CopyByDefault));
    }

    [Fact]
    public void LightCropMissedByTheHashIsFoundByTheFinerCheckAndStillDecidedByMetadata()
    {
        var original = VisualSignatureTests.Sign(VisualSignatureTests.Scene(1));
        var crop = VisualSignatureTests.Sign(VisualSignatureTests.Crop(VisualSignatureTests.Scene(1)));
        var archive = new[] { Photo(@"a\IMG_1.JPG") with { Visual = original } };

        // No capture time: linked to its original, but copied to be safe.
        var stripped = Run([Photo(@"i\crop.jpg", length: 90, time: null, sub: null, camera: null, w: 576, h: 432, sig: ~Picture) with { Visual = crop }], archive);
        Assert.Equal((PhotoClass.PossibleEdit, true, "IMG_1.JPG"), (stripped[0].Class, stripped[0].CopyByDefault, stripped[0].Match));
        Assert.Contains("finer picture check", stripped[0].Reason, StringComparison.Ordinal);

        // Same camera and capture instant: the same rule as any other edit.
        var kept = Run([Photo(@"i\crop.jpg", length: 90, w: 576, h: 432, sig: ~Picture) with { Visual = crop }], archive);
        Assert.Equal((PhotoClass.EditedCopy, false), (kept[0].Class, kept[0].CopyByDefault));

        // A different moment stays a separate original.
        var later = Run([Photo(@"i\crop.jpg", length: 90, time: "2024:05:01 10:00:02", w: 576, h: 432, sig: ~Picture) with { Visual = crop }], archive);
        Assert.Equal((PhotoClass.SimilarShot, true), (later[0].Class, later[0].CopyByDefault));
    }

    [Fact]
    public void FinerCheckNeedsACloseMatchOfTheSameShape()
    {
        var archive = new[] { Photo(@"a\IMG_1.JPG") with { Visual = VisualSignatureTests.Sign(VisualSignatureTests.Scene(1)) } };
        var other = Run([Photo(@"i\other.jpg", length: 90, sig: ~Picture) with { Visual = VisualSignatureTests.Sign(VisualSignatureTests.Scene(2)) }], archive);
        Assert.Equal((PhotoClass.Missing, true), (other[0].Class, other[0].CopyByDefault));
        var portrait = Run([Photo(@"i\tall.jpg", length: 90, w: 480, h: 640, sig: ~Picture) with { Visual = VisualSignatureTests.Sign(VisualSignatureTests.Scene(1)) }], archive);
        Assert.Equal(PhotoClass.Missing, portrait[0].Class);
        // When the hash already matches, the finer check is not consulted.
        var hashed = Run([Photo(@"i\resave.jpg", length: 90, time: null) with { Visual = VisualSignatureTests.Sign(VisualSignatureTests.Scene(2)) }], archive);
        Assert.Equal(PhotoClass.PossibleEdit, hashed[0].Class);
        Assert.DoesNotContain("finer picture check", hashed[0].Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void RawPartnerIsASeparateOriginalAndUnreadableIsNeverCopied()
    {
        var raw = Run([new PhotoFacts(@"i\IMG_1.CR2", 5000)], [Photo(@"a\2024\IMG_1.JPG")]);
        Assert.Equal((PhotoClass.Companion, true), (raw[0].Class, raw[0].CopyByDefault));
        var unreadable = Run([PhotoFacts.CannotRead(@"i\locked.jpg", "in use")], [Photo(@"a\IMG_1.JPG")]);
        Assert.Equal((PhotoClass.Unreadable, false), (unreadable[0].Class, unreadable[0].CopyByDefault));
    }

    [Fact]
    public void SignatureMarksBrightnessDirectionPerRow()
    {
        var grey = new byte[72];
        for (int y = 0; y < 8; y++) for (int x = 0; x < 9; x++) grey[y * 9 + x] = (byte)(x * 20); // brighter to the right
        Assert.Equal(0UL, PhotoReview.Signature(grey));
        for (int y = 0; y < 8; y++) for (int x = 0; x < 9; x++) grey[y * 9 + x] = (byte)(200 - x * 20);
        Assert.Equal(ulong.MaxValue, PhotoReview.Signature(grey));
        Assert.Equal(64, PhotoReview.Distance(0, ulong.MaxValue));
    }

    [Fact]
    public void CopyVerifiesNeverOverwritesAndWritesManifest()
    {
        string import = Directory.CreateDirectory(Path.Combine(root, "import")).FullName, dest = Path.Combine(root, "archive", "Imported");
        File.WriteAllText(Path.Combine(import, "a.jpg"), "alpha");
        File.WriteAllText(Path.Combine(import, "=b.jpg"), "beta");
        Directory.CreateDirectory(dest);
        File.WriteAllText(Path.Combine(dest, "a.jpg"), "existing");
        var results = CopyPlan.Execute([(Path.Combine(import, "a.jpg"), PhotoClass.Missing), (Path.Combine(import, "=b.jpg"), PhotoClass.SimilarShot), (Path.Combine(import, "gone.jpg"), PhotoClass.Missing)], dest);
        Assert.Equal("existing", File.ReadAllText(Path.Combine(dest, "a.jpg")));
        Assert.Equal("alpha", File.ReadAllText(Path.Combine(dest, "a (2).jpg")));
        Assert.Equal("beta", File.ReadAllText(Path.Combine(dest, "=b.jpg")));
        Assert.StartsWith("FAILED", results.Results[2].Result);
        Assert.True(results.Results[2].Failed);
        Assert.Equal(Path.Combine(dest, "import-manifest.csv"), results.Manifest);
        Assert.Empty(Directory.GetFiles(dest, "*.partial"));
        string manifest = File.ReadAllText(Path.Combine(dest, "import-manifest.csv"));
        Assert.Contains("copied and verified (SimilarShot)", manifest);
        Assert.Contains(Path.Combine(import, "=b.jpg") + "," + Path.Combine(dest, "=b.jpg") + ",", manifest); // full paths, never a leading formula character
        Assert.Equal("alpha", File.ReadAllText(Path.Combine(import, "a.jpg")));

        // Copying the same selection again adds nothing: identical files already there are recognised.
        var again = CopyPlan.Execute([(Path.Combine(import, "a.jpg"), PhotoClass.Missing), (Path.Combine(import, "=b.jpg"), PhotoClass.SimilarShot)], dest);
        Assert.All(again.Results, r => Assert.True(r.AlreadyThere));
        Assert.Equal(Path.Combine(dest, "a (2).jpg"), again.Results[0].Destination);
        Assert.Equal(Path.Combine(dest, "import-manifest (2).csv"), again.Manifest);
        Assert.Equal(["=b.jpg", "a (2).jpg", "a.jpg", "import-manifest (2).csv", "import-manifest.csv"], Directory.GetFiles(dest).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task AuditRefusesNestedFoldersAndSkipsCloudOnlyFiles()
    {
        string import = Directory.CreateDirectory(Path.Combine(root, "import")).FullName, archive = Directory.CreateDirectory(Path.Combine(root, "archive")).FullName;
        await Assert.ThrowsAsync<ArgumentException>(() => PhotoAudit.RunAsync(import, Path.Combine(import), (p, _) => Task.FromResult(new PhotoFacts(p, 1))));
        Directory.CreateDirectory(Path.Combine(import, "inner"));
        await Assert.ThrowsAsync<ArgumentException>(() => PhotoAudit.RunAsync(import, Path.Combine(import, "inner"), (p, _) => Task.FromResult(new PhotoFacts(p, 1))));
        string cloud = Path.Combine(archive, "cloud.jpg");
        File.WriteAllText(cloud, "x");
        File.SetAttributes(cloud, FileAttributes.Offline);
        File.WriteAllText(Path.Combine(import, "inner", "new.jpg"), "y");
        var read = new List<string>();
        var result = await PhotoAudit.RunAsync(import, archive, (p, _) => { read.Add(Path.GetFileName(p)); return Task.FromResult(new PhotoFacts(p, new FileInfo(p).Length)); });
        Assert.Equal(["new.jpg"], read);
        Assert.Contains(result.Notes, n => n.Contains("cloud.jpg is stored only in the cloud", StringComparison.Ordinal));
        Assert.Equal(Path.Combine("inner", "new.jpg"), Assert.Single(result.Reviews).Incoming);
        File.SetAttributes(cloud, FileAttributes.Normal);
    }
}
