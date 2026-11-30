namespace Shop.Catalog.PricingService;

public class PricingRulesRequest
{
    public DateTimeOffset AsOf { get; init; } = DateTimeOffset.UtcNow;
}

/// <summary>Request of the pricing.Pricing/PriceBasket call.</summary>
public class PricingServiceRequest
{
    public string Currency { get; init; } = "EUR";
    public List<string> Skus { get; init; } = new();
}

public class PricedItem
{
    public string Sku { get; init; } = "";
    public decimal Price { get; init; }
}

/// <summary>Skus without an active base price are left out of Items.</summary>
public class PricingServiceResponse
{
    public string Currency { get; init; } = "EUR";
    public List<PricedItem> Items { get; init; } = new();
}
