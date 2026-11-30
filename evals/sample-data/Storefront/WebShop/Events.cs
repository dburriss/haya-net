using System.Collections.Concurrent;

namespace Shop.Storefront.WebShop;

public abstract record StorefrontEvent(string SessionKey, DateTimeOffset At);

public record ProductViewed(string SessionKey, DateTimeOffset At, string Sku) : StorefrontEvent(SessionKey, At);

public record BasketLineAdded(string SessionKey, DateTimeOffset At, string BasketId, string Sku, int Quantity) : StorefrontEvent(SessionKey, At);

public record SearchPerformed(string SessionKey, DateTimeOffset At, string Query, int ResultCount) : StorefrontEvent(SessionKey, At);

public record CheckoutAbandoned(string SessionKey, DateTimeOffset At, string BasketId, string Step) : StorefrontEvent(SessionKey, At);

public interface IEventSink
{
    Task Publish(IReadOnlyList<StorefrontEvent> batch, CancellationToken ct);
}

/// <summary>Collects browsing events and hands them to a sink in batches so page views never wait on the network.</summary>
public class EventBuffer(IEventSink sink, EventBufferOptions options)
{
    private readonly ConcurrentQueue<StorefrontEvent> _pending = new();
    private int _count;

    public int Pending => Volatile.Read(ref _count);

    public async Task Add(StorefrontEvent evt, CancellationToken ct = default)
    {
        _pending.Enqueue(evt);
        if (Interlocked.Increment(ref _count) >= options.BatchSize) await Flush(ct);
    }

    public async Task Flush(CancellationToken ct = default)
    {
        var batch = new List<StorefrontEvent>(options.BatchSize);
        while (batch.Count < options.BatchSize && _pending.TryDequeue(out var evt))
        {
            batch.Add(evt);
            Interlocked.Decrement(ref _count);
        }

        if (batch.Count > 0) await sink.Publish(batch, ct);
    }
}

public class ConsoleEventSink : IEventSink
{
    public Task Publish(IReadOnlyList<StorefrontEvent> batch, CancellationToken ct)
    {
        foreach (var evt in batch) Console.WriteLine($"{evt.At:O} {evt.GetType().Name} {evt.SessionKey}");
        return Task.CompletedTask;
    }
}
