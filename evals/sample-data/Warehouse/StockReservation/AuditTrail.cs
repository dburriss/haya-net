namespace Shop.Warehouse.StockReservation;

/// <summary>Reservation changes are kept for a while so a disputed hold can be explained.</summary>
public static class AuditTrailRetention
{
    public const int KeepDays = 365;

    public static DateTimeOffset CutoffFor(DateTimeOffset now) => now.AddDays(-KeepDays);
}
