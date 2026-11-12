namespace Shop.Catalog.ProductImporter;

public record ProductDoc(string Sku, string Name, string Category, long PriceCents, string Currency)
{
    public static ProductDoc From(FeedRow row) => new(row.Sku, row.Name, row.Category, row.PriceCents, row.Currency);
}

public record ImportReport(string FeedId, int Applied, int Rejected, int Held, bool Aborted);

public static class PriceCheck
{
    // A supplier price that moves by more than half is far more likely a typo than a real change; a person looks at it first.
    private const double ImplausibleJump = 0.5;

    public static bool Plausible(long current, long incoming) =>
        current <= 0 || Math.Abs(incoming - current) <= current * ImplausibleJump;
}

public class SupplierFeedRequest
{
    public string FeedId { get; init; } = "";
}

public class CatalogDbRequest
{
    public IReadOnlyList<ProductDoc> Products { get; init; } = Array.Empty<ProductDoc>();
}
