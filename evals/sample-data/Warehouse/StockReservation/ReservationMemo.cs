namespace Shop.Warehouse.StockReservation;

/// <summary>Memo of the allocation plan computed for a basket, reused while the customer pays.</summary>
public static class ReservationMemo
{
    public static readonly TimeSpan Ttl = TimeSpan.FromMinutes(5);

    public static bool IsFresh(DateTimeOffset stored, DateTimeOffset now) => now - stored < Ttl;
}
