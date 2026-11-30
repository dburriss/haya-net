using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Shop.Ordering.OrderService;

public enum CheckState
{
    Ok,
    Warn,
    Fail
}

public record CheckResult(string Name, CheckState State, string? Message);

public interface IReadinessCheck
{
    Task<CheckResult> Run(CancellationToken ct);
}

/// <summary>Fails readiness when the unpaid backlog grows past what a sweep can clear in one go.</summary>
public class BacklogCheck(Func<Task<int>> countUnpaid, int limit) : IReadinessCheck
{
    public async Task<CheckResult> Run(CancellationToken ct)
    {
        var count = await countUnpaid();
        return count > limit
            ? new CheckResult("unpaid-backlog", CheckState.Warn, $"{count} unpaid orders waiting")
            : new CheckResult("unpaid-backlog", CheckState.Ok, null);
    }
}

public static class OrderTelemetry
{
    public const string Name = "Shop.Ordering.Orders";
    public static readonly ActivitySource Source = new(Name);
    private static readonly Meter Meter = new(Name);

    public static readonly Counter<long> Placed = Meter.CreateCounter<long>("orders.placed");
    public static readonly Counter<long> Cancelled = Meter.CreateCounter<long>("orders.cancelled");
    public static readonly Counter<long> Duplicates = Meter.CreateCounter<long>("orders.duplicate_requests");
    public static readonly Histogram<double> Total = Meter.CreateHistogram<double>("orders.total_value");
}

public class OrderRuleException(string message, string code) : Exception(message)
{
    public string Code { get; } = code;
}

public class OrderLimitException(string customerId) : OrderRuleException($"Customer {customerId} reached the daily order limit", "daily_limit");

public class StockShortException(IReadOnlyList<string> skus) : OrderRuleException($"No stock for {string.Join(", ", skus)}", "stock_short")
{
    public IReadOnlyList<string> Skus { get; } = skus;
}

public static class OrderEventTypes
{
    public const string Placed = "OrderPlaced";
    public const string Cancelled = "OrderCancelled";
    public const string Returned = "OrderReturned";
}

public record OrderPlaced(string OrderId, string CustomerId, decimal Total, string Currency, DateTimeOffset At);

public record OrderCancelled(string OrderId, string Reason, DateTimeOffset At);

/// <summary>Cheap in-process cache for order lookups made by the same request.</summary>
public class OrderLookupCache(TimeSpan ttl, Func<DateTimeOffset> clock)
{
    private readonly Dictionary<string, (Order Order, DateTimeOffset At)> _items = new();

    public Order? Get(string id) =>
        _items.TryGetValue(id, out var hit) && clock() - hit.At < ttl ? hit.Order : null;

    public void Put(Order order) => _items[order.Id] = (order, clock());

    public void Invalidate(string id) => _items.Remove(id);
}

public class StockLeaseTracker
{
    private readonly Dictionary<string, DateTimeOffset> _leases = new();

    public void Held(string orderId, DateTimeOffset until) => _leases[orderId] = until;

    public IEnumerable<string> Lapsed(DateTimeOffset now) => _leases.Where(l => l.Value <= now).Select(l => l.Key);

    public void Released(string orderId) => _leases.Remove(orderId);
}

public static class StatusHistory
{
    public static IReadOnlyList<StatusChange> Allowed(OrderStatus from) => from switch
    {
        OrderStatus.Placed => [new(from, OrderStatus.Paid, default), new(from, OrderStatus.Cancelled, default)],
        OrderStatus.Paid => [new(from, OrderStatus.Dispatched, default), new(from, OrderStatus.Cancelled, default)],
        OrderStatus.Dispatched => [new(from, OrderStatus.Delivered, default)],
        _ => []
    };
}
