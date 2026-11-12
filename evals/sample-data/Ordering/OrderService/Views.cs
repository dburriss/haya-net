namespace Shop.Ordering.OrderService;

/// <summary>Compact order used on account pages.</summary>
public record OrderSummary(string Id, string Number, string Status, decimal Total);

/// <summary>The order as the returns app sees it.</summary>
public record OrderSnapshot(string OrderId, string Status, DateTimeOffset DeliveredAt, long TotalCents, bool Opened);

/// <summary>Detail page: lines with their tax, status history.</summary>
public record OrderView(string Id, string Number, string Status, IReadOnlyList<OrderLineView> Lines, IReadOnlyList<StatusChange> History);

public record OrderLineView(string Sku, int Quantity, decimal Net, decimal Tax);

public record StatusChange(OrderStatus From, OrderStatus To, DateTimeOffset At);

public static class OrderViewMapper
{
    public static OrderSummary ToSummary(Order order, string number) => new(order.Id, number, order.Status.ToString(), order.Total);

    public static OrderLineView ToLineView(OrderLine line) =>
        new(line.Sku, line.Quantity, line.UnitPrice * line.Quantity, line.Tax);

    public static OrderView ToView(Order order, string number, IReadOnlyList<StatusChange> history) =>
        new(order.Id, number, order.Status.ToString(), order.Lines.Select(ToLineView).ToList(), history);

    public static OrderSnapshot ToSnapshot(Order order, DateTimeOffset deliveredAt) =>
        new(order.Id, order.Status.ToString(), deliveredAt, (long)(order.Total * 100m), false);
}

public static class OrderExtensions
{
    public static bool IsOpen(this Order order) => order.Status is OrderStatus.Placed or OrderStatus.Paid or OrderStatus.Dispatched;

    public static decimal TaxTotal(this Order order) => order.Lines.Sum(l => l.Tax);

    public static int UnitCount(this Order order) => order.Lines.Sum(l => l.Quantity);

    public static IEnumerable<OrderLine> LinesOver(this Order order, decimal amount) =>
        order.Lines.Where(l => l.UnitPrice * l.Quantity > amount);
}
