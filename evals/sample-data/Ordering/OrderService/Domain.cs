namespace Shop.Ordering.OrderService;

public record BasketLine(string Sku, int Quantity, decimal UnitPrice, string TaxClass);

public record Basket(string Id, string CustomerId, string Currency, IReadOnlyList<BasketLine> Lines, string? PaymentReference);

public enum OrderStatus
{
    Placed,
    Paid,
    Dispatched,
    Delivered,
    Cancelled
}

public record OrderLine(string Sku, int Quantity, decimal UnitPrice, decimal Tax);

public record Order(
    string Id,
    string CustomerId,
    string Currency,
    OrderStatus Status,
    IReadOnlyList<OrderLine> Lines,
    decimal Total,
    int Version);

public static class OrderStateMachine
{
    // Once the parcel has left the warehouse the order can only be returned, not cancelled.
    public static bool CanCancel(OrderStatus status) => status is OrderStatus.Placed or OrderStatus.Paid;

    public static OrderStatus Cancel(OrderStatus status) =>
        CanCancel(status)
            ? OrderStatus.Cancelled
            : throw new InvalidOperationException($"An order that is {status} cannot be cancelled");
}
