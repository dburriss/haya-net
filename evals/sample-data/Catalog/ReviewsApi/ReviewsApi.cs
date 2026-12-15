using Haya;
using MongoDB.Driver;

[assembly: App(
    Name = "ReviewsApi",
    Description = "Customer product reviews",
    System = "Catalog",
    Repository = "shop/reviewsapi",
    Owner = "Catalog team",
    Technology = ".NET 10",
    Kind = AppKind.Api,
    Lifecycle = "experimental",
    Tier = "3",
    Tags = new[] { "reviews", "customer-facing", "pii" })]

namespace Shop.Catalog.ReviewsApi;

[Responsibility(Description = "Accepts and lists reviews")]
public class ReviewsApi(ReviewsDbClient reviewsDb)
{
    private const int PageSize = 10;

    private readonly ReviewRules _rules = new();

    public async Task AddReview(Review review)
    {
        var verdict = _rules.Check(review);
        if (!verdict.IsValid) throw new ArgumentException(verdict.Reason);

        var now = DateTimeOffset.UtcNow;
        var earlier = await reviewsDb.FindByCustomer(review.Sku, review.CustomerId);
        if (earlier is not null)
        {
            if (!ReviewRules.StillEditable(earlier, now))
                throw new InvalidOperationException("This product has already been reviewed by you");
            review = review with { Id = earlier.Id, CreatedAt = earlier.CreatedAt };
        }

        await reviewsDb.PersistReviews(new ReviewsDbRequest { Review = review with { Status = ReviewRules.Moderate(review) } });
    }

    public async Task<IReadOnlyList<Review>> ListReviews(string sku)
    {
        var all = await reviewsDb.LoadForSku(sku);
        return all
            .Where(r => r.Status == ReviewStatus.Approved)
            .OrderByDescending(r => r.CreatedAt)
            .Take(PageSize)
            .ToList();
    }

    public async Task<RatingSummary> Summary(string sku)
    {
        var all = await reviewsDb.LoadForSku(sku);
        return RatingSummary.Of(all.Where(r => r.Status == ReviewStatus.Approved).Select(r => r.Rating).ToList());
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "MongoDB",
    Protocol = "MongoDB",
    DataDescription = "Persist reviews",
    Description = "Store for reviews",
    Name = "ReviewsDb",
    System = "Catalog",
    Relationship = Relationship.Internal,
    Repository = "shop/reviewsdb",
    Owner = "Catalog team")]
public class ReviewsDbClient(IMongoDatabase db)
{
    private IMongoCollection<Review> Reviews => db.GetCollection<Review>("reviews");

    public Task PersistReviews(ReviewsDbRequest request) =>
        Reviews.ReplaceOneAsync(new Dictionary<string, object?> { ["_id"] = request.Review.Id }, request.Review, upsert: true);

    public Task<Review?> FindByCustomer(string sku, string customerId) =>
        Reviews.FindOneAsync(new Dictionary<string, object?> { ["sku"] = sku, ["customerId"] = customerId });

    public Task<IReadOnlyList<Review>> LoadForSku(string sku) =>
        Reviews.FindAsync(new Dictionary<string, object?> { ["sku"] = sku }, 0, 500);
}
