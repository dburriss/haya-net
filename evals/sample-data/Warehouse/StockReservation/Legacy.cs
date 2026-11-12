namespace Shop.Warehouse.StockReservation;

[Obsolete("Fixed hold lengths were replaced by ReservationRules.HoldFor.")]
public static class FixedHoldLength
{
    public const int Minutes = 20;
}

public static class LegacyOrderRefs
{
    /// <summary>Orders imported from the old shop carry a "WS-" prefix that the new reservation tables do not store.</summary>
    public static string Strip(string orderId) =>
        orderId.StartsWith("WS-", StringComparison.Ordinal) ? orderId[3..] : orderId;
}
