namespace Shop.Warehouse.StockReservation;

public record ExtendHoldRequest(string OrderId, int ExtraMinutes);

public record HoldStatusResponse(string OrderId, bool Held, string Text);

/// <summary>Handlers behind the gRPC and HTTP surface. Each one returns a status code and a body.</summary>
public class ReservationEndpointHandlers(
    ReservationRequestChecker checker, ExtendHoldHandler extend, DescribeHoldHandler describe, ReservationEventLog log)
{
    public (int Status, string Message)? Precheck(StockReservationRequest request)
    {
        var failure = checker.Check(request);
        if (failure is null) return null;

        var status = failure == ReservationFailure.StoreUnavailable ? 503 : 422;
        return (status, ReservationMessages.For(failure.Value));
    }

    public async Task<(int Status, HoldStatusResponse Body)> Extend(ExtendHoldRequest request, CancellationToken ct = default)
    {
        var done = await extend.Handle(request.OrderId, request.ExtraMinutes, ct);
        return done
            ? (200, new HoldStatusResponse(request.OrderId, true, "Hold extended"))
            : (404, new HoldStatusResponse(request.OrderId, false, "No open hold"));
    }

    public async Task<(int Status, HoldStatusResponse Body)> Describe(string orderId, CancellationToken ct = default)
    {
        var view = await describe.Handle(orderId, ct);
        return view is null
            ? (404, new HoldStatusResponse(orderId, false, "No open hold"))
            : (200, new HoldStatusResponse(orderId, true, view.Text));
    }

    public int ExpiredToday() => log.Expired().Count();
}

public static class ReservationRoutes
{
    public const string Reserve = "/warehouse.stock.Reservations/Reserve";
    public const string Release = "/warehouse.stock.Reservations/Release";
    public const string Extend = "holds/{orderId}/extend";
    public const string Describe = "holds/{orderId}";
}

public class IdempotencyKeys
{
    private readonly Dictionary<string, (string Fingerprint, DateTimeOffset At)> _seen = new();

    // A retried call with the same key and the same body is answered from memory instead of being run again.
    public bool IsReplay(string key, StockReservationRequest request, DateTimeOffset now, TimeSpan memory)
    {
        var fingerprint = request.Fingerprint();
        if (_seen.TryGetValue(key, out var previous) && now - previous.At < memory)
            return previous.Fingerprint == fingerprint;

        _seen[key] = (fingerprint, now);
        return false;
    }
}
