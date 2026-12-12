using System.Text;
using System.Text.Json;

namespace ContextMenuManager.Core;

public sealed record ProfileEntry(string Scope,string Class,string Kind,string Name,string Handler);
public sealed record ProfileDifference(string State,ProfileEntry Entry,string? PreviousHandler);

public static class SupportProfile
{
    private const int MaximumEntries=2000, MaximumBytes=1_000_000;
    private static readonly HashSet<string> Classes=new(StringComparer.OrdinalIgnoreCase){"*","AllFilesystemObjects","Directory","Directory\\Background","Folder","Drive"};
    private static string Key(ProfileEntry e)=>string.Join('\u001f',e.Scope,e.Class,e.Kind,e.Name);
    private static void Validate(ProfileEntry e)
    {
        if(e.Scope is not ("HKCU" or "HKLM")||!Classes.Contains(e.Class)||e.Kind is not ("Legacy verb" or "Legacy handler")||
           string.IsNullOrWhiteSpace(e.Name)||e.Name.Length>256||e.Name.Any(char.IsControl)||e.Name.Contains('\\'))
            throw new ArgumentException("Unsupported profile entry.");
        if(e.Kind=="Legacy verb" ? e.Handler!="—" : e.Handler!="Unresolved"&&!Guid.TryParse(e.Handler,out _))
            throw new ArgumentException("Unsupported handler value.");
    }
    private static Dictionary<string,ProfileEntry> Map(IEnumerable<ProfileEntry> entries)
    {
        var result=new Dictionary<string,ProfileEntry>(StringComparer.OrdinalIgnoreCase);
        foreach(var e in entries)
        {
            Validate(e);
            if(result.Count>=MaximumEntries||!result.TryAdd(Key(e),e))throw new ArgumentException("Profile is too large or contains duplicate identities.");
        }
        return result;
    }
    public static IReadOnlyList<ProfileEntry> FromInventory(IEnumerable<ShellEntry> entries)
        =>Map(entries.Select(e=>new ProfileEntry(e.Scope,e.Class,e.Kind,e.Name,e.Handler))).Values.OrderBy(Key,StringComparer.OrdinalIgnoreCase).ToArray();
    public static string Encode(IEnumerable<ProfileEntry> entries)
    {
        var values=Map(entries).Values.OrderBy(Key,StringComparer.OrdinalIgnoreCase);
        using var stream=new MemoryStream();
        using(var writer=new Utf8JsonWriter(stream,new JsonWriterOptions{Indented=true}))
        {
            writer.WriteStartObject();writer.WriteNumber("version",1);writer.WriteStartArray("entries");
            foreach(var e in values)
            {
                writer.WriteStartObject();writer.WriteString("scope",e.Scope);writer.WriteString("class",e.Class);
                writer.WriteString("kind",e.Kind);writer.WriteString("name",e.Name);writer.WriteString("handler",e.Handler);writer.WriteEndObject();
            }
            writer.WriteEndArray();writer.WriteEndObject();
        }
        if(stream.Length>MaximumBytes)throw new ArgumentException("Profile exceeds byte limit.");
        return Encoding.UTF8.GetString(stream.ToArray());
    }
    private static void CheckFields(JsonElement objectValue,params string[] names)
    {
        if(objectValue.ValueKind!=JsonValueKind.Object)throw new ArgumentException("Expected a profile object.");
        var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var p in objectValue.EnumerateObject())
            if(!seen.Add(p.Name)||!names.Contains(p.Name,StringComparer.Ordinal))throw new ArgumentException("Unexpected or duplicate profile field.");
        if(seen.Count!=names.Length)throw new ArgumentException("Missing profile field.");
    }
    private static string Text(JsonElement row,string key)
    {
        var v=row.GetProperty(key);
        return v.ValueKind==JsonValueKind.String?v.GetString()!:throw new ArgumentException("Expected a profile string.");
    }
    public static IReadOnlyList<ProfileEntry> Decode(string json)
    {
        if(Encoding.UTF8.GetByteCount(json)>MaximumBytes)throw new ArgumentException("Profile exceeds byte limit.");
        using var doc=JsonDocument.Parse(json,new JsonDocumentOptions{MaxDepth=8});
        var root=doc.RootElement;CheckFields(root,"version","entries");
        if(!root.GetProperty("version").TryGetInt32(out int version)||version!=1)throw new ArgumentException("Unsupported profile version.");
        var rows=root.GetProperty("entries");
        if(rows.ValueKind!=JsonValueKind.Array||rows.GetArrayLength()>MaximumEntries)throw new ArgumentException("Invalid profile entries.");
        var values=new List<ProfileEntry>();
        foreach(var row in rows.EnumerateArray())
        {CheckFields(row,"scope","class","kind","name","handler");values.Add(new(Text(row,"scope"),Text(row,"class"),Text(row,"kind"),Text(row,"name"),Text(row,"handler")));}
        return Map(values).Values.ToArray();
    }
    public static IReadOnlyList<ProfileDifference> Compare(IEnumerable<ProfileEntry> baseline,IEnumerable<ProfileEntry> observed)
    {
        var a=Map(baseline);var b=Map(observed);var result=new List<ProfileDifference>();
        foreach(string key in a.Keys.Union(b.Keys,StringComparer.OrdinalIgnoreCase).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase))
        {
            bool before=a.TryGetValue(key,out var old),after=b.TryGetValue(key,out var now);
            if(!before)result.Add(new("Observed only",now!,null));
            else if(!after)result.Add(new("Baseline only (not observed)",old!,null));
            else if(!string.Equals(old!.Handler,now!.Handler,StringComparison.OrdinalIgnoreCase))result.Add(new("Handler differs",now,old.Handler));
        }
        return result.AsReadOnly();
    }
}
