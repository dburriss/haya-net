namespace Shop.Catalog.SearchIndexer;

/// <summary>Collects changes and releases them when the batch is full or has waited long enough.</summary>
public class ChangeBatcher(BulkOptions options, TimeProvider clock)
{
    private readonly List<ProductChanged> _pending = new();
    private DateTimeOffset _openedAt;

    public IReadOnlyList<ProductChanged>? Add(ProductChanged change)
    {
        if (_pending.Count == 0) _openedAt = clock.GetUtcNow();
        _pending.Add(change);
        return ShouldFlush() ? Flush() : null;
    }

    public IReadOnlyList<ProductChanged> Flush()
    {
        var batch = _pending.ToList();
        _pending.Clear();
        return batch;
    }

    private bool ShouldFlush() =>
        _pending.Count >= options.BatchSize || clock.GetUtcNow() - _openedAt >= options.MaxWait;
}

public static class LastWins
{
    /// <summary>A compacted topic can still hold several changes of one sku in a batch; only the newest is written.</summary>
    public static IReadOnlyList<ProductChanged> Collapse(IReadOnlyList<ProductChanged> batch) =>
        batch.Reverse().DistinctBy(c => c.Sku).Reverse().ToList();
}
