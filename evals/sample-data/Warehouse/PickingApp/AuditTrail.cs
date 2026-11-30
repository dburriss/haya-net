namespace Shop.Warehouse.PickingApp;

/// <summary>Scan events are only useful for a short while, then the picker's history is trimmed.</summary>
public static class AuditTrailRetention
{
    public const int KeepDays = 30;

    public static DateTimeOffset CutoffFor(DateTimeOffset now) => now.AddDays(-KeepDays);
}
