namespace Shop.Catalog.SearchApi;

/// <summary>Words customers type that the catalog spells differently. Applied after normalising, before the index is asked.</summary>
public class SynonymMap
{
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["telly"] = "tv",
        ["hoover"] = "vacuum",
        ["fridge"] = "refrigerator",
        ["mobile"] = "smartphone",
        ["trainers"] = "sneakers",
        ["biro"] = "pen"
    };

    public string Expand(string normalized)
    {
        var words = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var expanded = words.SelectMany(w => Aliases.TryGetValue(w, out var alias) ? new[] { w, alias } : new[] { w });
        return string.Join(' ', expanded.Distinct());
    }

    public bool Knows(string word) => Aliases.ContainsKey(word);
}
