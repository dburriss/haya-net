namespace Shop.Ordering.OrderService;

public class OrdersDbRequest
{
    public Order? Order { get; init; }
    public string RequestKey { get; init; } = "";
    public string? OrderId { get; init; }
    public OrderStatus? NewStatus { get; init; }
    public int ExpectedVersion { get; init; }
}

public class OrderEventsRequest
{
    public string Type { get; init; } = "";
    public string OrderId { get; init; } = "";
    public string Body { get; init; } = "{}";
}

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

public class TaxEngineRequest
{
    public string TaxClass { get; init; } = "";
    public string Currency { get; init; } = "";
}

public class TaxEngineReply
{
    public decimal Rate { get; init; }
}

/// <summary>What the order service needs from the warehouse; implemented by the stock reservation client.</summary>
public interface IStockReservations
{
    Task<bool> Hold(string orderId, IReadOnlyList<BasketLine> lines);
    Task Release(string orderId);
}
