namespace Shop.Billing.LedgerService;

public record EntryPosted(string Reference, string OrderId, long TotalCents, DateTimeOffset PostedAt);

public record PostingRejected(string Reference, string Problem, DateTimeOffset At);

/// <summary>Events waiting to be handed to the bus. Written next to the entry so neither is lost.</summary>
public class PostedEventOutbox
{
    private readonly Queue<EntryPosted> _queue = new();

    public void Add(EntryPosted posted) => _queue.Enqueue(posted);

    public IReadOnlyList<EntryPosted> Drain(int max)
    {
        var batch = new List<EntryPosted>();
        while (batch.Count < max && _queue.TryDequeue(out var next)) batch.Add(next);
        return batch;
    }

    public int Waiting => _queue.Count;
}
