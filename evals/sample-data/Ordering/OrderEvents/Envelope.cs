using System.Text.Json;

namespace Shop.Ordering.OrderEvents;

public record EventType(string Name, string Description);

public record OrderEventEnvelope(string Type, string OrderId, DateTimeOffset At, JsonElement Data);

public static class EnvelopeSerializer
{
    public static string Serialize(string type, string orderId, object data) =>
        JsonSerializer.Serialize(new OrderEventEnvelope(
            type, orderId, DateTimeOffset.UtcNow, JsonSerializer.SerializeToElement(data)));

    public static OrderEventEnvelope Parse(string json)
    {
        var envelope = JsonSerializer.Deserialize<OrderEventEnvelope>(json)
                       ?? throw new JsonException("Empty event");
        if (!OrderEvents.Types.Any(t => t.Name == envelope.Type))
            throw new JsonException($"Unknown order event type {envelope.Type}");
        return envelope;
    }
}
