namespace Shop.Catalog.CatalogApi;

public class CatalogDbRequest
{
    public string? Id { get; init; }
    public string? Category { get; init; }
    public int Skip { get; init; }
    public int Limit { get; init; } = Paging.DefaultSize;
}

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

public class PricingServiceResponse
{
    public List<PricedItem> Items { get; init; } = new();
}

public class StockLevelsRequest
{
    public List<string> Skus { get; init; } = new();
}

public class StockItem
{
    public string Sku { get; init; } = "";
    public int OnHand { get; init; }
}

public class StockLevelsResponse
{
    public List<StockItem> Items { get; init; } = new();
}
