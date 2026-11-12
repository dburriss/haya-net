namespace Shop.Billing.PaymentsApi;

public interface IPaymentEvent
{
    string AttemptId { get; }
    DateTimeOffset OccurredAt { get; }
}

public record PaymentAuthorisedEvent(string AttemptId, string OrderId, long AmountCents, string Reference, DateTimeOffset OccurredAt) : IPaymentEvent;

public record PaymentDeclinedEvent(string AttemptId, string OrderId, string Code, DateTimeOffset OccurredAt) : IPaymentEvent;

public record PaymentAbandonedEvent(string AttemptId, DateTimeOffset OccurredAt) : IPaymentEvent;

/// <summary>Collects events raised while a request is handled and hands them to subscribers after the reply is built.</summary>
public class PaymentEventBuffer
{
    private readonly List<IPaymentEvent> _pending = [];
    private readonly List<Action<IPaymentEvent>> _subscribers = [];

    public void Subscribe(Action<IPaymentEvent> handler) => _subscribers.Add(handler);

    public void Raise(IPaymentEvent paymentEvent) => _pending.Add(paymentEvent);

    public int Flush()
    {
        var count = _pending.Count;
        foreach (var e in _pending)
            foreach (var handler in _subscribers)
                handler(e);
        _pending.Clear();
        return count;
    }
}
