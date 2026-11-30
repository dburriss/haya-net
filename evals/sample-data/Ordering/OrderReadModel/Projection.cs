using System.Text.Json;

namespace Shop.Ordering.OrderReadModel;

public class StatusMap
{
    // Event types the read model knows, and the status each one leaves the order in.
    private static readonly Dictionary<string, string> Known = new()
    {
        ["OrderPlaced"] = "Placed",
        ["OrderCancelled"] = "Cancelled",
        ["OrderReturned"] = "ReturnRequested"
    };

    public bool TryStatus(string eventType, out string status) => Known.TryGetValue(eventType, out status!);
}

public class OrderProjector(StatusMap statuses)
{
    public OrdersViewDbRequest? ToRow(OrderEvent orderEvent)
    {
        if (!statuses.TryStatus(orderEvent.Type, out var status)) return null;

        var customer = orderEvent.Data.ValueKind == JsonValueKind.Object && orderEvent.Data.TryGetProperty("CustomerId", out var c)
            ? c.GetString() ?? ""
            : "";
        var total = orderEvent.Data.ValueKind == JsonValueKind.Object && orderEvent.Data.TryGetProperty("Total", out var t)
            ? (long)(t.GetDecimal() * 100m)
            : 0L;

        return new OrdersViewDbRequest
        {
            OrderId = orderEvent.OrderId,
            CustomerId = customer,
            Status = status,
            TotalCents = total,
            At = orderEvent.At,
            Offset = orderEvent.Offset
        };
    }
}
