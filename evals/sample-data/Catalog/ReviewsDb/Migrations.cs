namespace Shop.Catalog.ReviewsDb;

public record Migration(int Version, string Name, string Script);

public static class Migrations
{
    public static IReadOnlyList<Migration> All { get; } = new[]
    {
        new Migration(1, "create-reviews", "db.createCollection('reviews')"),
        new Migration(2, "sku-status-index", "db.reviews.createIndex({ sku: 1, status: 1, createdAt: -1 }, { name: 'ix_reviews_sku_status_created' })"),
        new Migration(3, "one-review-per-customer", "db.reviews.createIndex({ sku: 1, customerId: 1 }, { unique: true, name: 'ux_reviews_sku_customer' })"),
        new Migration(4, "status-to-string", "db.reviews.updateMany({ status: 0 }, { $set: { status: 'Pending' } })"),
        new Migration(5, "drop-reviewer-name", "db.reviews.updateMany({}, { $unset: { reviewerName: '' } })")
    };

    public static IReadOnlyList<Migration> Pending(int applied) => All.Where(m => m.Version > applied).ToList();
}
