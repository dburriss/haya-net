namespace Shop.Ordering.CheckoutApi;

[Obsolete("Use CheckoutRequestV2; V1 carried the card number fields that PCI scope no longer allows.")]
public record CheckoutRequestV1(string BasketId, string CardNumber, string Expiry, string Cvc);

public record CheckoutRequestV2(string BasketId, string PaymentToken, string? DeliveryAddress, string? Phone, string? ClientRequestId);

public record CheckoutResponseV2(string Status, string? OrderId, string? Message, IReadOnlyList<string> Problems, string? RetryAfter);

public static class RequestUpgrade
{
    public static CheckoutRequestV2 Normalise(CheckoutRequestV2 request) =>
        request with { Phone = PhoneFormat.Normalise(request.Phone), ClientRequestId = request.ClientRequestId ?? $"auto-{request.BasketId}" };

    public static IReadOnlyList<string> Check(CheckoutRequestV2 request, AddressValidator addresses)
    {
        var problems = new List<string>();
        if (request.DeliveryAddress is { } text)
        {
            var parsed = Address.TryParse(text);
            if (parsed is null) problems.Add("The delivery address could not be read");
            else problems.AddRange(addresses.Validate(parsed));
        }
        return problems;
    }
}

public record ProblemDetails(string Type, string Title, int Status, string? Detail);

public static class ProblemMapper
{
    public static ProblemDetails From(Exception error) => error switch
    {
        DuplicateSubmissionException e => new("duplicate", "Checkout already running", 409, e.Message),
        TokenExpiredException e => new("token-expired", "Payment token expired", 402, e.Message),
        CheckoutException e => new(e.Code, "Checkout failed", 422, e.Message),
        HttpRequestException => new("upstream", "A dependency did not answer", 502, null),
        _ => new("internal", "Unexpected error", 500, null)
    };
}

public record AuditRecord(string BasketId, string Event, string? Detail, DateTimeOffset At);

public class AuditLog
{
    private readonly List<AuditRecord> _records = new();

    public void Write(string basketId, string evt, string? detail = null) =>
        _records.Add(new AuditRecord(basketId, evt, detail, DateTimeOffset.UtcNow));

    public IReadOnlyList<AuditRecord> For(string basketId) => _records.Where(r => r.BasketId == basketId).ToList();

    public IEnumerable<AuditRecord> Declines() => _records.Where(r => r.Event == "declined");
}

public class ResponseCache(TimeSpan ttl, Func<DateTimeOffset> clock)
{
    private readonly Dictionary<string, (CheckoutResponseV2 Response, DateTimeOffset At)> _items = new();

    public CheckoutResponseV2? Get(string clientRequestId) =>
        _items.TryGetValue(clientRequestId, out var hit) && clock() - hit.At <= ttl ? hit.Response : null;

    public void Put(string clientRequestId, CheckoutResponseV2 response) => _items[clientRequestId] = (response, clock());
}

public record OutboxMessage(Guid Id, string Type, string Payload, DateTimeOffset CreatedAt, int Attempts);

public class Outbox
{
    private readonly List<OutboxMessage> _messages = new();

    public void Add(string type, string payload) => _messages.Add(new OutboxMessage(Guid.NewGuid(), type, payload, DateTimeOffset.UtcNow, 0));

    public IReadOnlyList<OutboxMessage> Due(int batch, int maxAttempts) =>
        _messages.Where(m => m.Attempts < maxAttempts).OrderBy(m => m.CreatedAt).Take(batch).ToList();

    public void Sent(Guid id) => _messages.RemoveAll(m => m.Id == id);

    public void Failed(Guid id)
    {
        var index = _messages.FindIndex(m => m.Id == id);
        if (index >= 0) _messages[index] = _messages[index] with { Attempts = _messages[index].Attempts + 1 };
    }
}
