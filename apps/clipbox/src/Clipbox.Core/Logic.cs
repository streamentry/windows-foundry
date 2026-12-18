namespace Clipbox.Core;
public sealed record Snippet(Guid Id,string Title,string Body,DateTimeOffset ExpiresAt);
public sealed class SnippetShelf
{
    private readonly List<Snippet> items=[];
    private void Prune(DateTimeOffset now)=>items.RemoveAll(x=>x.ExpiresAt<=now);
    public Snippet Add(string title,string body,int minutes,DateTimeOffset now)
    {
        Prune(now);
        title=title.Trim();
        if(title.Length is <1 or >80 || body.Length is <1 or >4096 || minutes is not (5 or 30 or 60))
            throw new ArgumentException("Use a name (1–80), text (1–4,096) and 5, 30 or 60 minutes.");
        if(items.Count>=100)throw new ArgumentException("Session limit of 100 snippets reached.");
        var item=new Snippet(Guid.NewGuid(),title,body,now.AddMinutes(minutes)); items.Add(item);return item;
    }
    public IReadOnlyList<Snippet> Find(string query,DateTimeOffset now)
    { Prune(now);return items.Where(x=>x.Title.Contains(query,StringComparison.OrdinalIgnoreCase)||x.Body.Contains(query,StringComparison.OrdinalIgnoreCase)).Reverse().ToArray(); }
    public Snippet? Get(Guid id,DateTimeOffset now){Prune(now);return items.FirstOrDefault(x=>x.Id==id);}
    public void Clear()=>items.Clear();
    public int Count(DateTimeOffset now){Prune(now);return items.Count;}
    /// <summary>Keeps captured text under an automatic name. A repeat of the same text replaces the older copy;
    /// at the 100-item limit the oldest captured item is dropped.</summary>
    public Snippet AddCaptured(string body,string source,int minutes,DateTimeOffset now)
    {
        Prune(now);
        items.RemoveAll(x=>x.Body==body);
        if(items.Count>=100)items.RemoveAt(0);
        var firstLine=body.Trim().Split('\n')[0].Trim();
        var title=$"{Path.GetFileNameWithoutExtension(source)}: {(firstLine.Length>60?firstLine[..60]+"…":firstLine)}";
        return Add(title.Length>80?title[..80]:title,body,minutes,now);
    }
}
