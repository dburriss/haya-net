namespace Shop.Catalog.ReviewsApi;

public record HelpfulVote(string ReviewId, string VoterId, DateTimeOffset At);

public record VoteResult(bool Counted, int Total, string? Reason);

public class VoteLedger(VotingOptions options, TimeProvider clock)
{
    private readonly List<HelpfulVote> _votes = new();

    public VoteResult Cast(Review review, string voterId)
    {
        if (!options.Enabled) return new VoteResult(false, Total(review.Id), "Voting is closed");
        if (!options.AllowOwnReview && review.CustomerId == voterId) return new VoteResult(false, Total(review.Id), "Not your own review");
        if (_votes.Any(v => v.ReviewId == review.Id && v.VoterId == voterId)) return new VoteResult(false, Total(review.Id), "Already voted");

        _votes.Add(new HelpfulVote(review.Id, voterId, clock.GetUtcNow()));
        return new VoteResult(true, Total(review.Id), null);
    }

    public int Total(string reviewId) => _votes.Count(v => v.ReviewId == reviewId);
}
