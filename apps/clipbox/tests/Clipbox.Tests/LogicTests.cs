using Clipbox.Core;
using Xunit;

namespace Clipbox.Tests;
public class LogicTests
{
    [Fact]
    public void ExplicitItemsExpireAndCannotBeRetrieved()
    {
        var shelf=new SnippetShelf();var now=DateTimeOffset.UnixEpoch;
        var s=shelf.Add("Example","body",5,now); Assert.Single(shelf.Find("BODY",now));
        Assert.Null(shelf.Get(s.Id,now.AddMinutes(5)));Assert.Empty(shelf.Find("",now.AddMinutes(5)));
    }
    [Fact]
    public void ClearsAllAndRejectsInvalidLimits()
    {
        var shelf=new SnippetShelf();shelf.Add("A","B",30,DateTimeOffset.UnixEpoch);
        shelf.Clear();Assert.Empty(shelf.Find("",DateTimeOffset.UnixEpoch));
        Assert.Throws<ArgumentException>(()=>shelf.Add("A",new string('x',4097),5,DateTimeOffset.UnixEpoch));
    }
}
