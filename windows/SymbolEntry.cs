using System.Text.Json;

namespace KarimEldamatyWindows;

/// Shared catalogue contract for the virtualised library and canvas placement.
public sealed class SymbolEntry
{
    private static readonly Lazy<IReadOnlyDictionary<string, SymbolEntry>> Catalog = new(() =>
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Resources", "SymbolCatalog.json");
        var entries = JsonSerializer.Deserialize<List<SymbolEntry>>(File.ReadAllText(path),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
        return entries.ToDictionary(entry => entry.Id, StringComparer.Ordinal);
    });

    internal static IReadOnlyCollection<SymbolEntry> All => (IReadOnlyCollection<SymbolEntry>)Catalog.Value.Values;
    internal static SymbolEntry? Find(string id) => Catalog.Value.GetValueOrDefault(id);
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string Diagram { get; set; } = "";
    public string Glyph { get; set; } = "";
    public List<string> Keywords { get; set; } = [];
    private string? searchText;
    internal string SearchText => searchText ??= $"{Name} {Category} {Glyph} {string.Join(' ', Keywords)}";
}
