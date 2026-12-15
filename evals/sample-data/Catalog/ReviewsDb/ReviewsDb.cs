using Haya;

[assembly: App(
    Name = "ReviewsDb",
    Description = "Store for reviews",
    System = "Catalog",
    Repository = "shop/reviewsdb",
    Owner = "Catalog team",
    Technology = "MongoDB",
    Kind = AppKind.Database,
    Lifecycle = "experimental",
    Tier = "3",
    Tags = new[] { "reviews", "pii", "storage" })]

namespace Shop.Catalog.ReviewsDb;

/// <summary>Collections and indexes of the reviews database.</summary>
[Responsibility(Description = "Stores reviews")]
public class ReviewsDb
{
    public const string Collection = "reviews";

    public static IReadOnlyList<IndexSpec> Indexes { get; } = new[]
    {
        // The database is what keeps a customer to one review per product, whatever the API does.
        new IndexSpec("ux_reviews_sku_customer", new[] { "sku", "customerId" }, Unique: true),
        new IndexSpec("ix_reviews_sku_status_created", new[] { "sku", "status", "-createdAt" }, Unique: false)
    };
}
