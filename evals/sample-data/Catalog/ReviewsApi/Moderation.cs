namespace Shop.Catalog.ReviewsApi;

public record ModerationItem(Review Review, DateTimeOffset QueuedAt);

public class ModerationQueue(TimeProvider clock)
{
    private readonly List<ModerationItem> _items = new();

    public void Enqueue(Review review) => _items.Add(new ModerationItem(review, clock.GetUtcNow()));

    public IReadOnlyList<ModerationItem> Oldest(int take) => _items.OrderBy(i => i.QueuedAt).Take(take).ToList();

    public Review? Release(string reviewId, bool approve)
    {
        var item = _items.FirstOrDefault(i => i.Review.Id == reviewId);
        if (item is null) return null;

        _items.Remove(item);
        return item.Review with { Status = approve ? ReviewStatus.Approved : ReviewStatus.Pending };
    }
}
