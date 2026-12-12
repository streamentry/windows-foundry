using DevProxy.Core;
using Xunit;

namespace DevProxy.Tests;

public class LogicTests
{
    [Fact]
    public void FindsContractChangesWithoutRenderingValues()
    {
        var changes = ContractDiff.Compare("""{"token":"secretA","x":1,"old":null}""", """{"token":"secretB","x":"1","new":true}""");
        Assert.Equal(4, changes.Count);
        Assert.Contains(changes, c => c.Path == "/x" && c.Kind == "Type or boolean changed");
        Assert.Contains(changes, c => c.Path == "/old" && c.Kind == "Removed");
        Assert.DoesNotContain("secret", string.Join(" ", changes), StringComparison.OrdinalIgnoreCase);
    }
    [Fact]
    public void IgnoresObjectKeyOrderAndEscapesPointer()
    {
        Assert.Empty(ContractDiff.Compare("""{"a":1,"b":2}""", """{"b":2,"a":1}"""));
        Assert.Equal("/a~1b~0", Assert.Single(ContractDiff.Compare("""{"a/b~":1}""", """{"a/b~":2}""")).Path);
    }
    [Fact]
    public void RefusesDuplicateKeys() => Assert.Throws<ArgumentException>(() => ContractDiff.Compare("""{"a":1,"a":2}""", "{}"));
}
