namespace Shop.Catalog.ReviewsApi;

public interface IReviewEvent
{
    string Sku { get; }
    DateTimeOffset At { get; }
}

public record ReviewSubmitted(string Sku, string ReviewId, int Rating, DateTimeOffset At) : IReviewEvent;

public record ReviewHeldForModeration(string Sku, string ReviewId, DateTimeOffset At) : IReviewEvent;

public record ReviewReplaced(string Sku, string ReviewId, DateTimeOffset At) : IReviewEvent;

public class ReviewEventSink
{
    private readonly List<IReviewEvent> _events = new();

    public void Publish(IReviewEvent e) => _events.Add(e);

    public IReadOnlyList<IReviewEvent> Pending => _events;
}
