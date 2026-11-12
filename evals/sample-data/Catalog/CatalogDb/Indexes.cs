namespace Shop.Catalog.CatalogDb;

/// <summary>An index on the products collection. ExpireAfter makes it a TTL index on a date field.</summary>
public record IndexSpec(string Name, IReadOnlyList<string> Fields, bool Unique, TimeSpan? ExpireAfter);
