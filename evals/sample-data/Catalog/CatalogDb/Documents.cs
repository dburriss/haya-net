namespace Shop.Catalog.CatalogDb;

/// <summary>Shape of a document in the products collection, for tooling that reads the database directly.</summary>
public record ProductDocument(
    string Sku,
    string Name,
    string Category,
    string Brand,
    long PriceCents,
    string Currency,
    DateTimeOffset? DiscontinuedAt);

public record ProductCountByCategory(string Category, int Products);

public static class ProductQueries
{
    public const string ActiveInCategory = "db.products.find({ category: <category>, discontinuedAt: null }).sort({ name: 1 })";
    public const string ExpiringSoon = "db.products.find({ discontinuedAt: { $lt: new Date(Date.now() - 25 * 864e5) } })";
    public const string CountByCategory = "db.products.aggregate([{ $match: { discontinuedAt: null } }, { $group: { _id: '$category', n: { $sum: 1 } } }])";
}
