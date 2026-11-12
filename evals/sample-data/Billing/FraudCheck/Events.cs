namespace Shop.Billing.FraudCheck;

public record OrderScored(string BasketId, double Score, DateTimeOffset At);

public record OrderHeldForReview(string BasketId, double Score, DateTimeOffset At);

public record ModelBypassed(string Reason, DateTimeOffset At);

public class FraudEventLog
{
    private readonly List<object> _events = [];

    public void Add(object e) => _events.Add(e);

    public IEnumerable<T> Of<T>() => _events.OfType<T>();

    public int Count => _events.Count;
}
