namespace Shop.Warehouse.PickingApp;

public record PickLine(string Sku, int Quantity);

public record PickScan(string Sku, int Quantity, string PickerId);

public record PickedLine(string Sku, int Quantity);

/// <summary>Body of POST shipments/picked on the shipment service.</summary>
public record PickedConfirmation(string OrderId, IReadOnlyList<PickedLine> Lines, string PickedBy);

public class PickedReply
{
    public string ShipmentId { get; init; } = "";
}

public class StockLevelsQuery
{
    public List<string> Skus { get; init; } = new();
}

public class StockLevelsReplyDto
{
    public List<StockLevelDto> Lines { get; init; } = new();
}

public class StockLevelDto
{
    public string Sku { get; init; } = "";
    public int Available { get; init; }
}
