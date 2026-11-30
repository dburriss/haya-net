namespace Shop.Billing.InvoiceWorker;

public enum Delivery
{
    Process,
    DeadLetter
}

/// <summary>Counts how many times each event came back. An event that keeps returning is parked on the dead letter topic.</summary>
public class PoisonTracker(InvoicingOptions options)
{
    private readonly Dictionary<string, int> _deliveries = new();

    public Delivery Seen(string eventKey)
    {
        var count = _deliveries.GetValueOrDefault(eventKey) + 1;
        _deliveries[eventKey] = count;
        return count > options.MaxDeliveries ? Delivery.DeadLetter : Delivery.Process;
    }

    public void Done(string eventKey) => _deliveries.Remove(eventKey);

    public int InFlight => _deliveries.Count;
}

public record DeadLetter(string Key, string Payload, int Deliveries, DateTimeOffset At);

public class DeadLetterBox
{
    private readonly List<DeadLetter> _parked = [];

    public void Park(DeadLetter letter) => _parked.Add(letter);

    public IReadOnlyList<DeadLetter> Parked => _parked;
}
