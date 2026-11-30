namespace Shop.Storefront.WebShop;

/// <summary>One row on the "my orders" page. Not the same shape as the order summaries of other systems.</summary>
public record OrderSummary(string OrderId, DateTimeOffset PlacedAt, string Total, string Status);

public record OrderSnapshot(string OrderId, IReadOnlyList<ProductCard> Lines, string ShippingAddress);

public record OrderView(OrderSummary Summary, OrderSnapshot Details, bool CanReturn);

public class OrderHistoryPresenter
{
    // Parcels can be sent back for two weeks after the order was placed.
    private static readonly TimeSpan ReturnWindow = TimeSpan.FromDays(14);

    public OrderView Present(OrderSummary summary, OrderSnapshot snapshot, DateTimeOffset now) =>
        new(summary, snapshot, summary.Status == "delivered" && now - summary.PlacedAt <= ReturnWindow);

    public IReadOnlyList<OrderSummary> NewestFirst(IEnumerable<OrderSummary> orders, int take) =>
        orders.OrderByDescending(o => o.PlacedAt).Take(take).ToList();

    public string StatusLabel(string status) => status switch
    {
        "placed" => "We are preparing your order",
        "shipped" => "On its way",
        "delivered" => "Delivered",
        "cancelled" => "Cancelled",
        _ => "Unknown"
    };
}
