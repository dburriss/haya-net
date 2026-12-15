using Haya;

[assembly: App(
    Name = "OrderEvents",
    Description = "Stream of order lifecycle events",
    System = "Ordering",
    Repository = "shop/orderevents",
    Owner = "Ordering team",
    Technology = "Kafka",
    Kind = AppKind.Queue,
    Lifecycle = "production",
    Tier = "1",
    Tags = new[] { "event-driven", "orders" })]

namespace Shop.Ordering.OrderEvents;

/// <summary>Contract of the order events topic: name, key, partitioning and event types.</summary>
[Responsibility(Description = "Carries order lifecycle events")]
public class OrderEvents
{
    public const string Topic = "ordering.order-events.v1";
    public const int Partitions = 12;
    public static readonly TimeSpan Retention = TimeSpan.FromDays(14);

    public static IReadOnlyList<EventType> Types { get; } = new[]
    {
        new EventType("OrderPlaced", "Emitted once an order is stored"),
        new EventType("OrderCancelled", "Emitted when an order is cancelled before dispatch"),
        new EventType("OrderReturned", "Emitted when a return is accepted")
    };

    // Messages for one order share a key, so a consumer sees them in order.
    public static string KeyFor(string orderId) => orderId;
}
