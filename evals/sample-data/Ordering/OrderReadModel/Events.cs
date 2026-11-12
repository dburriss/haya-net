using System.Text.Json;

namespace Shop.Ordering.OrderReadModel;

public record OrderEvent(string Type, string OrderId, long Offset, DateTimeOffset At, JsonElement Data);

public class OrderEventsRequest
{
    public string Topic { get; init; } = "ordering.order-events.v1";
    public TimeSpan Wait { get; init; } = TimeSpan.FromSeconds(1);
}

public class OrdersViewDbRequest
{
    public string OrderId { get; init; } = "";
    public string CustomerId { get; init; } = "";
    public string Status { get; init; } = "";
    public int LineCount { get; init; }
    public long TotalCents { get; init; }
    public DateTimeOffset At { get; init; }
    public long Offset { get; init; }
}

public static class EventParser
{
    public static OrderEvent? Parse(string json, long offset)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (!root.TryGetProperty("Type", out var type) || !root.TryGetProperty("OrderId", out var id)) return null;
        var data = root.TryGetProperty("Body", out var body) && body.ValueKind == JsonValueKind.String
            ? JsonDocument.Parse(body.GetString()!).RootElement.Clone()
            : default;
        return new OrderEvent(type.GetString()!, id.GetString()!, offset, DateTimeOffset.UtcNow, data);
    }
}
