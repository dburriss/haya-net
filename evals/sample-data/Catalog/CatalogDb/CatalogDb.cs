using Haya;

[assembly: App(
    Name = "CatalogDb",
    Description = "Store for products",
    System = "Catalog",
    Repository = "shop/catalogdb",
    Owner = "Catalog team",
    Technology = "MongoDB",
    Kind = AppKind.Database,
    Lifecycle = "production",
    Tier = "1",
    Tags = new[] { "catalog", "storage" })]

namespace Shop.Catalog.CatalogDb;

/// <summary>Collections and indexes of the product database.</summary>
[Responsibility(Description = "Stores products")]
public class CatalogDb
{
    public const string Collection = "products";

    public static IReadOnlyList<IndexSpec> Indexes { get; } = new[]
    {
        new IndexSpec("ux_products_sku", new[] { "sku" }, Unique: true, ExpireAfter: null),
        new IndexSpec("ix_products_category_name", new[] { "category", "name" }, Unique: false, ExpireAfter: null),
        // Discontinued products linger for a month so links and baskets that still point at them can be explained,
        // then Mongo removes the document by itself.
        new IndexSpec("ttl_products_discontinued", new[] { "discontinuedAt" }, Unique: false, ExpireAfter: TimeSpan.FromDays(30))
    };
}
