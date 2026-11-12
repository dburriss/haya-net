namespace Shop.Catalog.ReviewsDb;

public record ReviewDocument(string Id, string Sku, string CustomerId, int Rating, string Text, DateTimeOffset CreatedAt, string Status);

public record ReviewCountBySku(string Sku, int Approved, int Held);

public static class ReviewQueries
{
    public const string ApprovedForSku = "db.reviews.find({ sku: <sku>, status: 'Approved' }).sort({ createdAt: -1 }).limit(10)";
    public const string ModerationBacklog = "db.reviews.find({ status: 'Held' }).sort({ createdAt: 1 })";
    public const string CountBySku = "db.reviews.aggregate([{ $group: { _id: '$sku', approved: { $sum: { $cond: [{ $eq: ['$status', 'Approved'] }, 1, 0] } } } }])";
}
