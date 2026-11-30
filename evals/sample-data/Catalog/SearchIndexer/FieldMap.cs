namespace Shop.Catalog.SearchIndexer;

/// <summary>One field of the product index. A field without a boost of its own is ranked with the default weight.</summary>
public record IndexedField(string Name, bool Searchable, bool Stored, bool Facet, int? Boost = null)
{
    public int EffectiveBoost => Boost ?? RankingDefaults.FieldBoost;
}

public static class RankingDefaults
{
    public const int FieldBoost = 2;
}

public static class ProductFieldMap
{
    public static readonly IndexedField[] Fields =
    [
        new("title", Searchable: true, Stored: true, Facet: false, Boost: 5),
        new("subtitle", Searchable: true, Stored: true, Facet: false, Boost: 3),
        new("brand", Searchable: true, Stored: true, Facet: true, Boost: 2),
        new("description", Searchable: true, Stored: false, Facet: false),
        new("short_description", Searchable: true, Stored: true, Facet: false),
        new("sku", Searchable: true, Stored: true, Facet: false, Boost: 1),
        new("ean", Searchable: true, Stored: true, Facet: false, Boost: 1),
        new("category_path", Searchable: true, Stored: true, Facet: true),
        new("color", Searchable: true, Stored: true, Facet: false),
        new("material", Searchable: true, Stored: true, Facet: false, Boost: 1),
        new("tags", Searchable: true, Stored: true, Facet: false, Boost: 2),
        new("manufacturer_part", Searchable: false, Stored: true, Facet: false, Boost: 4),
        new("price", Searchable: false, Stored: true, Facet: true),
        new("rating", Searchable: false, Stored: true, Facet: false),
        new("model_name", Searchable: true, Stored: true, Facet: false, Boost: 3),
        new("series", Searchable: true, Stored: true, Facet: false, Boost: 2),
        new("availability", Searchable: false, Stored: true, Facet: true),
        new("supplier_notes", Searchable: true, Stored: false, Facet: false, Boost: 3),
    ];

    public static IEnumerable<IndexedField> Ranked(int minBoost) =>
        Fields.Where(f => f.Searchable && f.EffectiveBoost >= minBoost);
}
