using System.Text.Json;

namespace Shop.Analytics.EventCollector;

// Three shapes of "an order" live in this app. They look alike but carry different things:
// the summary is what reports count, the snapshot is the full payload kept for audits, the view is what the status page shows.

public sealed record OrderSummary(string OrderId, string Status, long TotalCents, string Currency);

public sealed record OrderSnapshot(string OrderId, string Type, DateTimeOffset At, string RawPayload);

public sealed record OrderView(string OrderId, string Label, string Age);

public static class OrderMapper
{
    public static OrderSummary ToSummary(OrderEventMessage message) => new(
        message.OrderId,
        StatusFor(message.Type),
        JsonPeek.Long(message.Data, "totalCents") ?? 0,
        JsonPeek.String(message.Data, "currency") ?? "EUR");

    public static OrderSnapshot ToSnapshot(OrderEventMessage message) =>
        new(message.OrderId, message.Type, message.At, message.Data.GetRawText());

    public static OrderView ToView(OrderEventMessage message, DateTimeOffset now) =>
        new(message.OrderId, $"{message.Type} ({StatusFor(message.Type)})", FormatAge(now - message.At));

    public static string StatusFor(string type) => type switch
    {
        "OrderPlaced" => "open",
        "OrderCancelled" => "cancelled",
        "OrderReturned" => "returned",
        _ => "unknown"
    };

    private static string FormatAge(TimeSpan age) =>
        age.TotalHours >= 1 ? $"{(int)age.TotalHours}h" : $"{Math.Max(0, (int)age.TotalMinutes)}m";
}

public sealed record ProductChangeSummary(string ProductId, string Change, bool IsDeletion);

public static class CatalogMapper
{
    public static ProductChangeSummary ToSummary(CatalogChangeMessage message) =>
        new(message.ProductId, message.Change, string.Equals(message.Change, "Deleted", StringComparison.OrdinalIgnoreCase));

    public static string ToLogLine(CatalogChangeMessage message) =>
        $"{message.ProductId} {message.Change} at {message.ChangedAt:O}" + (message.Data is { } d ? $" ({d.GetRawText().Length} bytes)" : "");
}

/// <summary>Domain events raised inside the collector, used for in-process notifications.</summary>
public abstract record CollectorEvent(DateTimeOffset At);

public sealed record CycleCompleted(DateTimeOffset At, int Written, int Parked) : CollectorEvent(At);

public sealed record BatchReplayed(DateTimeOffset At, string Topic, int Messages) : CollectorEvent(At);

public sealed record CircuitStateChanged(DateTimeOffset At, BreakerState State) : CollectorEvent(At);

public sealed class CollectorEventBus
{
    private readonly List<Action<CollectorEvent>> _handlers = new();

    public void Subscribe(Action<CollectorEvent> handler) => _handlers.Add(handler);

    public void Publish(CollectorEvent e)
    {
        foreach (var handler in _handlers) handler(e);
    }
}
