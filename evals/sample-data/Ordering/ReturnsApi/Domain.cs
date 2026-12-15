namespace Shop.Ordering.ReturnsApi;

public enum ReturnReason
{
    Faulty,
    WrongItem,
    ChangedMind,
    Other
}

public enum ReturnState
{
    Accepted,
    Rejected,
    Refunded
}

public record ReturnRequest(string Id, string OrderId, ReturnReason Reason, ReturnState State, string? Note);

public record OrderSnapshot(string OrderId, string Status, DateTimeOffset DeliveredAt, long TotalCents, bool Opened);

public class ReturnPolicy
{
    public int WindowDays { get; init; } = 30;
    public decimal OpenedItemFee { get; init; } = 0.10m;

    public bool WithinWindow(OrderSnapshot order, DateTimeOffset now) =>
        now - order.DeliveredAt <= TimeSpan.FromDays(WindowDays);

    // A faulty item is always refunded in full; otherwise an opened one costs a handling fee.
    public long RefundCents(OrderSnapshot order, ReturnReason reason) =>
        reason == ReturnReason.Faulty || !order.Opened
            ? order.TotalCents
            : (long)Math.Floor(order.TotalCents * (1m - OpenedItemFee));

    public Money RefundAmount(OrderSnapshot order, string currency, ReturnReason reason) =>
        Money.FromCents(RefundCents(order, reason), currency);

    // The carrier only collects parcels in the Netherlands and Belgium.
    public bool CanCollectFrom(Address address) => address.IsComplete() && address.Country is "NL" or "BE";
}
