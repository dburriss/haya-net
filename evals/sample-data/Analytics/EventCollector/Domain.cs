using System.Text.Json;

namespace Shop.Analytics.EventCollector;

public sealed class CollectionReport
{
    public int Written { get; set; }
    public int Parked { get; set; }
}

public static class EventParser
{
    private static readonly HashSet<string> OrderTypes = ["OrderPlaced", "OrderCancelled", "OrderReturned"];

    // Unknown order types are parked rather than dropped, so a new event type is found in the dead letters.
    public static OrderEventMessage? ParseOrderEvent(string json)
    {
        var message = Deserialize<OrderEventMessage>(json);
        return message is not null && OrderTypes.Contains(message.Type) ? message : null;
    }

    public static CatalogChangeMessage? ParseCatalogChange(string json)
    {
        var message = Deserialize<CatalogChangeMessage>(json);
        return message is { ProductId.Length: > 0 } ? message : null;
    }

    private static T? Deserialize<T>(string json) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

public static class EventRow
{
    public static IDictionary<string, object?> FromOrder(OrderEventMessage message) => new Dictionary<string, object?>
    {
        ["event_date"] = DateOnly.FromDateTime(message.At.UtcDateTime).ToString("yyyy-MM-dd"),
        ["event_type"] = message.Type,
        ["event_key"] = message.OrderId,
        ["occurred_at"] = message.At,
        ["source"] = "ordering",
        ["payload"] = message.Data.GetRawText()
    };

    public static IDictionary<string, object?> FromCatalog(CatalogChangeMessage message) => new Dictionary<string, object?>
    {
        ["event_date"] = DateOnly.FromDateTime(message.ChangedAt.UtcDateTime).ToString("yyyy-MM-dd"),
        ["event_type"] = $"Product{message.Change}",
        ["event_key"] = message.ProductId,
        ["occurred_at"] = message.ChangedAt,
        ["source"] = "catalog",
        ["payload"] = message.Data?.GetRawText() ?? "{}"
    };
}
