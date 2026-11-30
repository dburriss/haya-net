namespace Shop.Billing.RefundService;

public record RefundRequested(string OrderId, long AmountCents, string Reason, DateTimeOffset At);

public record RefundCompleted(string RefundId, string ChargeId, long AmountCents, DateTimeOffset At);

public record RefundParked(string ChargeId, string Why, DateTimeOffset At);

public class RefundEventTrail
{
    private readonly List<object> _events = [];

    public void Record(object refundEvent) => _events.Add(refundEvent);

    public IEnumerable<T> Of<T>() => _events.OfType<T>();

    public int Count => _events.Count;
}
