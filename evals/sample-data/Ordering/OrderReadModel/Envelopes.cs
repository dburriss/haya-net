using System.Text.Json;

namespace Shop.Ordering.OrderReadModel;

/// <summary>Envelope written by the first version of the order service, before the body became a nested document.</summary>
[Obsolete("Only archived replays contain V1 envelopes.")]
public record EnvelopeV1(string Type, string OrderId, string CustomerId, decimal Total);

public record EnvelopeV2(string Type, string OrderId, DateTimeOffset At, JsonElement Data);

public static class EnvelopeReader
{
    public static EnvelopeV2? ReadV2(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<EnvelopeV2>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string? SchemaVersion(IReadOnlyDictionary<string, string> headers) =>
        headers.TryGetValue("schema-version", out var v) ? v : null;

    public static bool IsSupported(string? version) => version is null or "1";
}

public record PageOf<T>(IReadOnlyList<T> Items, string? Cursor);

public static class PagedReading
{
    public const int PageSize = 50;

    public static PageOf<T> Take<T>(IReadOnlyList<T> all, string? cursor)
    {
        var start = int.TryParse(cursor, out var c) ? c : 0;
        var items = all.Skip(start).Take(PageSize).ToList();
        return new PageOf<T>(items, start + PageSize < all.Count ? (start + PageSize).ToString() : null);
    }
}

public record ProblemBody(string Type, string Title, int Status, string? Detail);

public static class ProblemTranslator
{
    public static ProblemBody From(Exception error) => error switch
    {
        MalformedEventException e => new("malformed-event", "Event could not be parsed", 422, e.Raw),
        ProjectionException e => new("projection", "Projection failed", 500, $"order {e.OrderId}"),
        JsonException => new("bad-json", "Body is not valid JSON", 400, null),
        _ => new("internal", "Unexpected error", 500, null)
    };
}

public record ProjectionAudit(string OrderId, long Offset, string Outcome, DateTimeOffset At);

public class ProjectionAuditLog(int capacity = 1000)
{
    private readonly LinkedList<ProjectionAudit> _items = new();

    public void Add(string orderId, long offset, string outcome)
    {
        _items.AddLast(new ProjectionAudit(orderId, offset, outcome, DateTimeOffset.UtcNow));
        while (_items.Count > capacity) _items.RemoveFirst();
    }

    public IEnumerable<ProjectionAudit> For(string orderId) => _items.Where(i => i.OrderId == orderId);

    public IReadOnlyDictionary<string, int> Outcomes() => _items.GroupBy(i => i.Outcome).ToDictionary(g => g.Key, g => g.Count());
}
