namespace Shop.Warehouse.StockReservation;

/// <summary>Checks a reserve request against the limits in configuration before any stock is touched.</summary>
public class ReservationRequestChecker(ReservationOptions options)
{
    public ReservationFailure? Check(StockReservationRequest request)
    {
        var lines = ReservationRules.Normalise(request.Quantities);
        if (lines.Count == 0) return ReservationFailure.EmptyOrder;
        if (lines.Count > options.MaxLinesPerOrder) return ReservationFailure.TooManyLines;
        if (lines.Values.Any(q => q > options.MaxUnitsPerLine)) return ReservationFailure.QuantityTooLarge;
        return null;
    }
}

/// <summary>Extends the hold of an order that is still being paid for.</summary>
public class ExtendHoldHandler(IHoldStore holds, ReservationOptions options, TimeProvider clock, ReservationEventLog log)
{
    private static readonly TimeSpan MaxExtension = TimeSpan.FromMinutes(30);

    public async Task<bool> Handle(string orderId, int extraMinutes, CancellationToken ct = default)
    {
        var current = await holds.ForOrder(orderId, ct);
        if (current.Count == 0) return false;

        var extension = TimeSpan.FromMinutes(Math.Clamp(extraMinutes, 1, (int)MaxExtension.TotalMinutes));
        var target = current.Max(h => h.ExpiresAt) + extension;
        var changed = await holds.Extend(orderId, target, ct);
        if (changed > 0) log.Add(new HoldPlaced(orderId, current.Count, target));
        return changed > 0;
    }

    public DateTimeOffset DefaultExpiry() => clock.GetUtcNow().AddMinutes(options.DefaultHoldMinutes);
}

public class DescribeHoldHandler(IHoldStore holds)
{
    public async Task<HoldView?> Handle(string orderId, CancellationToken ct = default)
    {
        var rows = await holds.ForOrder(orderId, ct);
        return rows.Count == 0 ? null : HoldMapper.ToView(HoldMapper.Summarise(orderId, rows));
    }
}
