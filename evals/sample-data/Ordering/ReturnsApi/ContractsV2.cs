namespace Shop.Ordering.ReturnsApi;

[Obsolete("Use ReturnResponseV2. V1 had no refund amount.")]
public record ReturnResponseV1(string Id, string State);

public record ReturnResponseV2(string Id, string State, string Step, long? RefundCents, string? Message, DateTimeOffset? Deadline);

public record ReturnItemRequest(string Sku, int Quantity, bool Opened);

public record RequestReturnV2(string OrderId, string Reason, List<ReturnItemRequest>? Items, string? Note);

public record Paged<T>(IReadOnlyList<T> Items, string? NextCursor);

public static class ReturnContractMapper
{
    public static ReturnResponseV2 ToV2(ReturnRequest request, ReturnStep step, long? refund, DateTimeOffset? deadline) =>
        new(request.Id, request.State.ToString(), step.ToString(), refund, request.Note, deadline);

#pragma warning disable CS0618
    public static ReturnResponseV1 ToV1(ReturnRequest request) => new(request.Id, request.State.ToString());
#pragma warning restore CS0618
}

public static class ReturnPaging
{
    public const int PageSize = 30;

    public static Paged<T> Page<T>(IReadOnlyList<T> all, string? cursor)
    {
        var start = int.TryParse(cursor, out var c) ? Math.Max(0, c) : 0;
        var items = all.Skip(start).Take(PageSize).ToList();
        return new Paged<T>(items, start + PageSize < all.Count ? (start + PageSize).ToString() : null);
    }
}

public record Problem(string Type, string Title, int Status, string? Detail);

public static class ProblemFactory
{
    public static Problem From(Exception error) => error switch
    {
        WindowClosedException e => new(e.Code, "Return window closed", 422, e.Message),
        TooManyOpenReturnsException e => new(e.Code, "Too many open returns", 429, e.Message),
        ReturnRuleException e => new(e.Code, "Return rule broken", 422, e.Message),
        KeyNotFoundException => new("order-not-found", "No such order", 404, null),
        HttpRequestException => new("upstream", "A dependency did not answer", 502, null),
        _ => new("internal", "Unexpected error", 500, null)
    };
}

public record ReturnAudit(string ReturnId, string Action, DateTimeOffset At, string? Detail);

public class ReturnAuditLog
{
    private readonly List<ReturnAudit> _entries = new();

    public void Write(string returnId, string action, string? detail = null) =>
        _entries.Add(new ReturnAudit(returnId, action, DateTimeOffset.UtcNow, detail));

    public IReadOnlyList<ReturnAudit> For(string returnId) => _entries.Where(e => e.ReturnId == returnId).ToList();
}

public class ReturnIdempotency(TimeSpan keep, Func<DateTimeOffset> clock)
{
    private readonly Dictionary<string, (ReturnResponseV2 Response, DateTimeOffset At)> _items = new();

    public ReturnResponseV2? Replay(string key) =>
        _items.TryGetValue(key, out var hit) && clock() - hit.At <= keep ? hit.Response : null;

    public void Store(string key, ReturnResponseV2 response) => _items[key] = (response, clock());
}
