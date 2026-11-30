namespace Shop.Catalog.CatalogApi;

public interface IBrowseEvent
{
    DateTimeOffset At { get; }
}

public record ProductViewed(string ProductId, string Sku, DateTimeOffset At) : IBrowseEvent;

public record CategoryBrowsed(string Category, int Page, int Shown, DateTimeOffset At) : IBrowseEvent;

public record ListingTrimmed(string Category, int Asked, int Served, DateTimeOffset At) : IBrowseEvent;

/// <summary>Keeps the last events in memory until the telemetry flush picks them up.</summary>
public class BrowseEventBuffer(int capacity = 256)
{
    private readonly Queue<IBrowseEvent> _queue = new();

    public void Add(IBrowseEvent browse)
    {
        _queue.Enqueue(browse);
        while (_queue.Count > capacity) _queue.Dequeue();
    }

    public IReadOnlyList<IBrowseEvent> Drain()
    {
        var all = _queue.ToList();
        _queue.Clear();
        return all;
    }
}
