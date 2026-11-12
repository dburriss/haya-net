namespace Shop.Warehouse.StockReservation;

/// <summary>Request of the gRPC methods Reserve and Release. Release reads only OrderId.</summary>
public class StockReservationRequest
{
    public string OrderId { get; init; } = "";
    public Dictionary<string, int> Quantities { get; init; } = new();
    public int HoldMinutes { get; init; }
}

public class StockReservationReply
{
    public bool Reserved { get; init; }
    public List<string> ShortSkus { get; init; } = new();
}
