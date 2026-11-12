namespace Shop.Catalog.ReviewsApi;

/// <summary>Orders the reviews of one product: well-liked reviews first, then the newest.</summary>
public class ReviewOrdering(DisplayOptions options, VoteLedger votes)
{
    public IReadOnlyList<Review> Arrange(IEnumerable<Review> reviews) =>
        reviews
            .OrderByDescending(r => votes.Total(r.Id) >= options.PinAfterHelpfulVotes)
            .ThenByDescending(r => r.CreatedAt)
            .ToList();
}
