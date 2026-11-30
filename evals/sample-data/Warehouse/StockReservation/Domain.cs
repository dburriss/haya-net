namespace Shop.Warehouse.StockReservation;

public static class ReservationRules
{
    public const int DefaultHoldMinutes = 10;
    public const int MaxHoldMinutes = 60;

    public static TimeSpan HoldFor(int requestedMinutes) =>
        TimeSpan.FromMinutes(Math.Clamp(requestedMinutes <= 0 ? DefaultHoldMinutes : requestedMinutes, 1, MaxHoldMinutes));

    public static Dictionary<string, int> Normalise(IReadOnlyDictionary<string, int> quantities) =>
        quantities
            .Where(q => !string.IsNullOrWhiteSpace(q.Key) && q.Value > 0)
            .ToDictionary(q => q.Key.Trim(), q => q.Value);
}

public record StockHold(string OrderId, string Sku, int Quantity, DateTimeOffset ExpiresAt)
{
    public bool IsExpired(DateTimeOffset now) => ExpiresAt <= now;
}

public static class ReservationAudit
{
    public static string Describe(StockHold hold) =>
        $"{hold.OrderId}: {hold.Quantity} x {hold.Sku} until {hold.ExpiresAt:u}";
}
