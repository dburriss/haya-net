namespace Shop.Catalog.ReviewsApi;

public record ReviewCard(string Id, int Stars, string Snippet, bool Truncated, string When, int Helpful);

public record ReviewSummary(string Sku, int Count, double Shown);

public record ReviewSnapshot(string Id, string Sku, int Rating, ReviewStatus Status, DateTimeOffset TakenAt);

public record ReviewView(string Id, string Text);

public class ReviewMapper(DisplayOptions display, VoteLedger votes)
{
    public ReviewCard ToCard(Review review)
    {
        var cut = review.Text.Length > display.SnippetLength;
        var snippet = cut ? review.Text[..display.SnippetLength].TrimEnd() + "…" : review.Text;
        return new ReviewCard(review.Id, review.Rating, snippet, cut, review.CreatedAt.ToString(display.DateFormat), votes.Total(review.Id));
    }

    public ReviewSummary ToSummary(string sku, RatingSummary summary) => new(sku, summary.Count, summary.Shown);

    public ReviewSnapshot ToSnapshot(Review review, TimeProvider clock) =>
        new(review.Id, review.Sku, review.Rating, review.Status, clock.GetUtcNow());

    public ReviewView ToView(Review review) => new(review.Id, review.Text);
}
