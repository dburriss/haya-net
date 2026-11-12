namespace Shop.Storefront.MobileBff;

public static class ParcelMapper
{
    public static string Label(string stage) => stage switch
    {
        "label_created" => "Order is being packed",
        "in_depot" => "At the parcel depot",
        "out_for_delivery" => "Out for delivery today",
        "delivered" => "Delivered",
        "exception" => "Delivery problem",
        _ => "Status unknown"
    };

    public static ParcelCard ToCard(ParcelView view) => new(view.OrderId, Label(view.Stage), view.EstimatedDelivery, view.Stage == "out_for_delivery");
}

public record ParcelCard(string OrderId, string Headline, string Estimate, bool ShowMap);

/// <summary>Row of the mobile order list. Distinct from the order summaries other apps keep.</summary>
public record OrderSummary(string OrderId, string Placed, string Total);

public record OrderSnapshot(string OrderId, int Lines, bool Delivered);

public static class ProductListMapper
{
    public static IReadOnlyList<CompactProduct> Compact(IEnumerable<MobileProductSummary> items) =>
        items.Select(i => new CompactProduct(i.Sku, i.Title, i.Price)).ToList();
}

public record CompactProduct(string Sku, string Title, string Price);
