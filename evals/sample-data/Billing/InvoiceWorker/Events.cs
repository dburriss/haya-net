namespace Shop.Billing.InvoiceWorker;

public record InvoiceIssued(string Number, string OrderId, DateTimeOffset At);

public record InvoiceSent(string Number, string Recipient, DateTimeOffset At);

public record InvoiceWaiting(string OrderId, long MissingCents, DateTimeOffset At);

public class InvoiceEventLog
{
    private readonly List<object> _events = [];

    public void Add(object e) => _events.Add(e);

    public IEnumerable<T> Of<T>() => _events.OfType<T>();

    public int Count => _events.Count;
}
