namespace ContextMenuManager.Core;

public sealed record ShellEntry(string Scope, string Class, string Kind, string Name, string Label, string RegistryPath, string Handler);
public static class Inventory
{
    public static string NormalizeHandler(string? value) => Guid.TryParse(value,out var id) ? id.ToString("B").ToUpperInvariant() : "Unresolved";
    public static IReadOnlyList<ShellEntry> Filter(IEnumerable<ShellEntry> entries,string query)
    {
        if(query.Length>256)throw new ArgumentException("Search term is too long.");
        string q=query.Trim();
        return entries.Where(x=>q.Length==0 || new[]{x.Scope,x.Class,x.Kind,x.Name,x.Label,x.RegistryPath,x.Handler}.Any(v=>v.Contains(q,StringComparison.OrdinalIgnoreCase)))
            .OrderBy(x=>x.Scope,StringComparer.OrdinalIgnoreCase).ThenBy(x=>x.Class,StringComparer.OrdinalIgnoreCase).ThenBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
