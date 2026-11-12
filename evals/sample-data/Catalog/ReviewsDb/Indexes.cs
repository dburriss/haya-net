namespace Shop.Catalog.ReviewsDb;

/// <summary>Fields in index order. A leading minus means descending.</summary>
public record IndexSpec(string Name, IReadOnlyList<string> Fields, bool Unique);
