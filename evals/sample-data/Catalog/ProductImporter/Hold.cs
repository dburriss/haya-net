namespace Shop.Catalog.ProductImporter;

public record HeldPrice(string Sku, long Current, long Incoming, DateTimeOffset HeldAt);

/// <summary>Prices that moved too far wait here for a person to approve or reject them.</summary>
public class HoldQueue(HoldOptions options, TimeProvider clock)
{
    private readonly List<HeldPrice> _held = new();

    public bool Add(string sku, long current, long incoming)
    {
        _held.RemoveAll(h => h.Sku == sku);
        if (_held.Count >= options.MaxHeld) return false;

        _held.Add(new HeldPrice(sku, current, incoming, clock.GetUtcNow()));
        return true;
    }

    public IReadOnlyList<HeldPrice> Waiting() => _held.OrderBy(h => h.HeldAt).ToList();

    public int DropStale()
    {
        var cutoff = clock.GetUtcNow() - options.ReviewWindow;
        return _held.RemoveAll(h => h.HeldAt < cutoff);
    }

    public HeldPrice? Approve(string sku)
    {
        var found = _held.FirstOrDefault(h => h.Sku == sku);
        if (found is not null) _held.Remove(found);
        return found;
    }
}
