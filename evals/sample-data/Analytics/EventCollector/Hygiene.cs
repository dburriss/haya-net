using System.Text.Json;
using System.Text.Json.Nodes;

namespace Shop.Analytics.EventCollector;

/// <summary>Remembers the most recent event keys so a replayed batch does not insert the same row twice.</summary>
public sealed class EventDeduplicator(int window)
{
    private readonly Queue<string> _order = new();
    private readonly HashSet<string> _seen = new();

    public int Count => _seen.Count;

    /// <summary>True the first time a key is offered, false for repeats still inside the window.</summary>
    public bool TryAccept(string type, string key, DateTimeOffset at)
    {
        var id = $"{type}|{key}|{at.ToUnixTimeMilliseconds()}";
        if (!_seen.Add(id)) return false;

        _order.Enqueue(id);
        while (_order.Count > window)
            _seen.Remove(_order.Dequeue());
        return true;
    }
}

/// <summary>Blanks out personal data in payloads before they are stored.</summary>
public sealed class PayloadRedactor(IEnumerable<string> fields)
{
    public const string Mask = "***";

    private readonly HashSet<string> _fields = new(fields, StringComparer.OrdinalIgnoreCase);

    public string Redact(string rawJson)
    {
        var node = JsonNode.Parse(rawJson);
        if (node is null) return rawJson;
        Walk(node);
        return node.ToJsonString();
    }

    private void Walk(JsonNode node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var key in obj.Select(p => p.Key).ToList())
                {
                    if (_fields.Contains(key)) obj[key] = Mask;
                    else if (obj[key] is { } child) Walk(child);
                }
                break;
            case JsonArray array:
                foreach (var item in array)
                    if (item is not null) Walk(item);
                break;
        }
    }
}

/// <summary>Deterministic sampling so the same product always makes the same keep/drop decision.</summary>
public static class Sampling
{
    public static bool Keep(string key, double rate)
    {
        if (rate >= 1.0) return true;
        if (rate <= 0.0) return false;
        var bucket = Math.Abs(StableHash(key)) % 1000;
        return bucket < rate * 1000;
    }

    private static int StableHash(string text)
    {
        unchecked
        {
            var hash = 17;
            foreach (var c in text) hash = hash * 31 + c;
            return hash;
        }
    }
}

public static class JsonPeek
{
    public static string? String(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    public static long? Long(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.TryGetInt64(out var number)
            ? number
            : null;
}
