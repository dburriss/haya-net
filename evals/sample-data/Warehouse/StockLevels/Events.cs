namespace Shop.Warehouse.StockLevels;

public interface IStockEvent
{
    string Sku { get; }
    DateTimeOffset OccurredAt { get; }
}

public record StockLevelChanged(string Sku, int Before, int After, DateTimeOffset OccurredAt) : IStockEvent;

public record StockRanLow(string Sku, int Free, DateTimeOffset OccurredAt) : IStockEvent;

public record StockSoldOut(string Sku, DateTimeOffset OccurredAt) : IStockEvent;

public interface IStockEventSink
{
    void Publish(IStockEvent stockEvent);
}

/// <summary>Collects events until the outbox flush drains them.</summary>
public class BufferedStockEventSink : IStockEventSink
{
    private readonly Queue<IStockEvent> _pending = new();

    public int Count => _pending.Count;

    public void Publish(IStockEvent stockEvent) => _pending.Enqueue(stockEvent);

    public IReadOnlyList<IStockEvent> Drain(int max)
    {
        var batch = new List<IStockEvent>();
        while (batch.Count < max && _pending.TryDequeue(out var next))
            batch.Add(next);
        return batch;
    }
}

public static class StockEventFactory
{
    // An event is only raised when the status class changes, not on every unit sold.
    public static IEnumerable<IStockEvent> Between(StockLevelSnapshot before, StockLevelSnapshot after)
    {
        if (before.Free == after.Free) yield break;

        yield return new StockLevelChanged(after.Sku, before.Free, after.Free, after.TakenAt);

        var was = StockLevelPolicy.StatusFor(before.Free);
        var now = StockLevelPolicy.StatusFor(after.Free);
        if (was == now) yield break;

        if (now == StockStatus.OutOfStock) yield return new StockSoldOut(after.Sku, after.TakenAt);
        else if (now == StockStatus.Low) yield return new StockRanLow(after.Sku, after.Free, after.TakenAt);
    }
}
