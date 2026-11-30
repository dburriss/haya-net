namespace Shop.Ordering.BasketApi;

/// <summary>RFC 7807 style problem body.</summary>
public record ProblemDetails(string Type, string Title, int Status, string? Detail, string? Instance, Dictionary<string, object?>? Extensions = null);

public static class ProblemMapper
{
    private const string BaseUri = "https://errors.shop.example/basket/";

    public static ProblemDetails From(Exception error, string? instance = null) => error switch
    {
        BasketLockedException e => Make("locked", "Basket is locked", 423, e.Message, instance),
        UnknownSkuException e => Make("unknown-sku", "Unknown product", 404, e.Message, instance),
        BasketException e => Make(e.Code, "Basket rule broken", 422, e.Message, instance),
        FormatException e => Make("bad-format", "Malformed value", 400, e.Message, instance),
        TimeoutException => Make("pricing-timeout", "Pricing is slow", 503, null, instance),
        _ => Make("internal", "Unexpected error", 500, null, instance)
    };

    private static ProblemDetails Make(string code, string title, int status, string? detail, string? instance) =>
        new(BaseUri + code, title, status, detail, instance);
}

/// <summary>Append only trail of what happened to a basket, for support questions.</summary>
public record AuditEntry(string BasketId, string Action, string? Detail, DateTimeOffset At, string? Actor);

public class AuditTrail
{
    private readonly List<AuditEntry> _entries = new();

    public void Write(string basketId, string action, string? detail = null, string? actor = null) =>
        _entries.Add(new AuditEntry(basketId, action, detail, DateTimeOffset.UtcNow, actor));

    public IReadOnlyList<AuditEntry> For(string basketId) => _entries.Where(e => e.BasketId == basketId).ToList();

    public IReadOnlyList<AuditEntry> Between(DateTimeOffset from, DateTimeOffset to) =>
        _entries.Where(e => e.At >= from && e.At < to).OrderBy(e => e.At).ToList();
}

/// <summary>Replays the first answer for a repeated request id instead of applying the change twice.</summary>
public class IdempotencyStore(TimeSpan keep, Func<DateTimeOffset> clock)
{
    private readonly Dictionary<string, (string Response, DateTimeOffset At)> _seen = new();

    public bool TryReplay(string requestId, out string response)
    {
        response = "";
        if (!_seen.TryGetValue(requestId, out var hit) || clock() - hit.At > keep) return false;
        response = hit.Response;
        return true;
    }

    public void Remember(string requestId, string response) => _seen[requestId] = (response, clock());

    public int Purge() =>
        _seen.Where(e => clock() - e.Value.At > keep).Select(e => e.Key).ToList().Count(_seen.Remove);
}

/// <summary>Events queued for hand over; a sender drains them in order and acknowledges each.</summary>
public class EventOutbox
{
    private readonly Queue<(Guid Id, object Event)> _pending = new();

    public Guid Add(object evt)
    {
        var id = Guid.NewGuid();
        _pending.Enqueue((id, evt));
        return id;
    }

    public IEnumerable<(Guid Id, object Event)> Peek(int max) => _pending.Take(max).ToList();

    public void Acknowledge(Guid id)
    {
        if (_pending.Count > 0 && _pending.Peek().Id == id) _pending.Dequeue();
    }

    public int Count => _pending.Count;
}
