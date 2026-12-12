using ReferenceCounter.Core;
using Foundry.Storage;
using Xunit;

namespace ReferenceCounter.Tests;

public class TextCounterTests
{
    [Theory]
    [InlineData("", 0)]
    [InlineData("abc", 3)]
    [InlineData("e\u0301", 1)]
    [InlineData("👨‍👩‍👧‍👦", 1)]
    public void CountsTextElements(string text, int count) => Assert.Equal(count, TextCounter.Count(text));

    [Fact]
    public void StorageIsIsolated() => Assert.NotEqual(AppPaths.Local("one"), AppPaths.Local("two"));

    [Theory]
    [InlineData("../bad")]
    [InlineData("CON")]
    [InlineData("bad/dir")]
    public void RejectsInvalidSlug(string slug) => Assert.Throws<ArgumentException>(() => AppPaths.Local(slug));
}
