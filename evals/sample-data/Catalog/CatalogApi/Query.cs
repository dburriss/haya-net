namespace Shop.Catalog.CatalogApi;

/// <summary>Adds the price and the stock position to products read from the catalog.</summary>
public class ProductQuery(PricingServiceClient pricing, AvailabilityService availability)
{
    public async Task<IReadOnlyList<ProductView>> Enrich(IReadOnlyList<Product> items, string currency)
    {
        var skus = items.Select(p => p.Sku).ToList();
        var priced = await pricing.Prices(new PricingServiceRequest { Currency = currency, Skus = skus });
        var levels = await availability.For(skus);

        return items
            .Select(p => new ProductView(
                p,
                priced.Items.FirstOrDefault(i => i.Sku == p.Sku)?.Price,
                levels.GetValueOrDefault(p.Sku, Availability.Unconfirmed)))
            .ToList();
    }
}

public class AvailabilityService(StockLevelsClient stockLevels)
{
    // Units kept back for damaged goods and counting errors; they are never sold online.
    private const int SafetyStock = 2;
    private const int RunningLow = 5;

    public async Task<Dictionary<string, Availability>> For(IReadOnlyList<string> skus)
    {
        try
        {
            var response = await stockLevels.Availability(new StockLevelsRequest { Skus = skus.ToList() });
            return response.Items.ToDictionary(i => i.Sku, i => Classify(i.OnHand));
        }
        catch (TimeoutException)
        {
            return skus.Distinct().ToDictionary(s => s, _ => Availability.Unconfirmed);
        }
    }

    public static Availability Classify(int onHand)
    {
        var sellable = onHand - SafetyStock;
        if (sellable <= 0) return Availability.OutOfStock;
        return sellable <= RunningLow ? Availability.LowStock : Availability.InStock;
    }
}
