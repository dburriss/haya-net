namespace Shop.Ordering.OrderService;

[Obsolete("Use OrderResponseV2. V1 reported totals as floating point euros.")]
public record OrderResponseV1(string Id, string Status, double Total);

public record OrderResponseV2(string Id, string Number, string Status, AmountDto Total, IReadOnlyList<OrderLineResponse> Lines, DateTimeOffset PlacedAt);

public record OrderLineResponse(string Sku, int Quantity, AmountDto UnitPrice, AmountDto Tax);

public record AmountDto(long Cents, string Currency);

public record PageRequest(string? Cursor, int? Size);

public record Page<T>(IReadOnlyList<T> Items, string? Next);

public static class ContractMapping
{
    public static AmountDto ToDto(Amount amount) => new(amount.ToCents(), amount.Currency);

    public static OrderResponseV2 ToV2(Order order, string number, DateTimeOffset placedAt) =>
        new(order.Id, number, order.Status.ToString(), ToDto(new Amount(order.Total, order.Currency)),
            order.Lines.Select(l => new OrderLineResponse(l.Sku, l.Quantity, ToDto(new Amount(l.UnitPrice, order.Currency)), ToDto(new Amount(l.Tax, order.Currency)))).ToList(),
            placedAt);

#pragma warning disable CS0618
    public static OrderResponseV1 ToV1(Order order) => new(order.Id, order.Status.ToString(), (double)order.Total);
#pragma warning restore CS0618
}

public static class Pagination
{
    public const int DefaultSize = 20;
    public const int MaxSize = 50;

    public static Page<T> Slice<T>(IReadOnlyList<T> all, PageRequest request)
    {
        var size = Math.Clamp(request.Size ?? DefaultSize, 1, MaxSize);
        var start = int.TryParse(request.Cursor, out var c) ? Math.Clamp(c, 0, all.Count) : 0;
        var items = all.Skip(start).Take(size).ToList();
        return new Page<T>(items, start + size < all.Count ? (start + size).ToString() : null);
    }
}

public record ProblemDetails(string Type, string Title, int Status, string? Detail);

public static class ProblemMapper
{
    public static ProblemDetails From(Exception error) => error switch
    {
        OrderLimitException e => new(e.Code, "Too many orders today", 429, e.Message),
        StockShortException e => new(e.Code, "Out of stock", 409, e.Message),
        OrderRuleException e => new(e.Code, "Order rule broken", 422, e.Message),
        KeyNotFoundException e => new("not-found", "No such order", 404, e.Message),
        InvalidOperationException e => new("conflict", "Order was changed", 409, e.Message),
        _ => new("internal", "Unexpected error", 500, null)
    };
}

public record AuditLine(string OrderId, string Action, string? Actor, DateTimeOffset At, string? Detail);

public class OrderAuditLog
{
    private readonly List<AuditLine> _lines = new();

    public void Record(string orderId, string action, string? actor = null, string? detail = null) =>
        _lines.Add(new AuditLine(orderId, action, actor, DateTimeOffset.UtcNow, detail));

    public IReadOnlyList<AuditLine> For(string orderId) => _lines.Where(l => l.OrderId == orderId).ToList();

    public int CountSince(DateTimeOffset since) => _lines.Count(l => l.At >= since);
}
