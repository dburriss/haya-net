namespace Shop.Catalog.ReviewsApi;

public enum ReviewStatus
{
    Pending,
    Approved,
    Held
}

public record Review(
    string Id,
    string Sku,
    string CustomerId,
    int Rating,
    string Text,
    DateTimeOffset CreatedAt,
    ReviewStatus Status = ReviewStatus.Pending);

public record RatingSummary(int Count, double Shown)
{
    // A product with two five-star reviews should not outrank one with two hundred 4.8s,
    // so every product starts with a handful of imaginary middling ratings.
    private const int PriorWeight = 5;
    private const double PriorMean = 3.5;

    public static RatingSummary Of(IReadOnlyList<int> ratings) =>
        new(ratings.Count, Math.Round((ratings.Sum() + PriorWeight * PriorMean) / (ratings.Count + PriorWeight), 1));
}
