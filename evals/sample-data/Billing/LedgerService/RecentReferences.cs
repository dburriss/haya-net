namespace Shop.Billing.LedgerService;

/// <summary>Remembers the latest references so an obvious replay is answered without a database round trip.</summary>
public class RecentReferences(LedgerOptions options)
{
    private readonly LinkedList<string> _order = new();
    private readonly HashSet<string> _set = [];

    public bool Contains(string reference) => _set.Contains(reference);

    public void Add(string reference)
    {
        if (!_set.Add(reference)) return;
        _order.AddLast(reference);
        while (_order.Count > options.RecentReferenceCapacity)
        {
            _set.Remove(_order.First!.Value);
            _order.RemoveFirst();
        }
    }

    public int Count => _set.Count;
}
