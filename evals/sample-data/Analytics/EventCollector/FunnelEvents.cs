namespace Shop.Analytics.EventCollector;

public static class FunnelSets
{
    public static readonly string[] Browse =
        ["page_view", "product_view", "search", "category_view", "wishlist_add", "banner_click"];

    public static readonly string[] Cart =
        ["cart_add", "cart_remove", "cart_view", "Product_View", "coupon_apply", "wishlist_add"];

    public static readonly string[] Checkout =
        ["checkout_start", "address_entered", "payment_selected", "payment_failed", "order_placed", "cart_view", "coupon_apply"];

    // Seen in the funnel but not part of the conversion rate.
    public static readonly string[] Excluded = ["cart_remove", "payment_failed", "coupon_apply", "internal_ping"];
}

/// <summary>The event names the conversion dashboard counts. Names are compared without regard to case.</summary>
public static class CheckoutFunnel
{
    public static readonly IReadOnlySet<string> Counted = Build();

    private static HashSet<string> Build()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        names.UnionWith(FunnelSets.Cart);
        names.UnionWith(FunnelSets.Checkout);
        names.UnionWith(FunnelSets.Browse.Where(e => e.EndsWith("_view", StringComparison.Ordinal)));
        names.ExceptWith(FunnelSets.Excluded);
        return names;
    }
}
