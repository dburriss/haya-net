using System.Text.Json;

namespace Shop.Analytics.EventCollector;

// Ordering's envelope: one JSON document per message, keyed by order id.
public sealed record OrderEventMessage(string Type, string OrderId, DateTimeOffset At, JsonElement Data);

// Catalog's product-change message, keyed by product id. Data is absent for deletions.
public sealed record CatalogChangeMessage(string ProductId, string Change, DateTimeOffset ChangedAt, JsonElement? Data);
