namespace Shop.Storefront.MobileBff;

public record QueuedAction(string Id, string Kind, string Payload, DateTimeOffset QueuedAt);

/// <summary>Actions a device performed while offline, replayed in order once it reconnects.</summary>
public class OfflineActionQueue(MobileBffOptions options)
{
    private readonly Queue<QueuedAction> _items = new();

    public int Count => _items.Count;

    public bool TryEnqueue(QueuedAction action)
    {
        if (_items.Count >= options.OfflineQueueLimit) return false;
        _items.Enqueue(action);
        return true;
    }

    public IEnumerable<QueuedAction> Drain(DateTimeOffset now, TimeSpan maxAge)
    {
        while (_items.TryDequeue(out var action))
        {
            if (now - action.QueuedAt <= maxAge) yield return action;
        }
    }
}

public class ReplayReport
{
    public int Applied { get; private set; }
    public int Dropped { get; private set; }

    public void Applies() => Applied++;

    public void Drops() => Dropped++;
}
