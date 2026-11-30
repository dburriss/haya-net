namespace Shop.Catalog.PricingService;

/// <summary>Statements of the price-history export that finance runs from a console. Not executed by the service.</summary>
public static class PriceHistorySql
{
    public const string Insert =
        "INSERT INTO price_history (sku, amount_cents, discounted, calculated_at) VALUES (@sku, @amount, @discounted, @at)";

    public const string Latest =
        "SELECT sku, amount_cents, discounted FROM price_history WHERE sku = @sku ORDER BY calculated_at DESC LIMIT 1";

    public const string Prune =
        "DELETE FROM price_history WHERE calculated_at < now() - interval '400 days'";
}

public record PriceHistoryRow(string Sku, long AmountCents, bool Discounted, DateTimeOffset CalculatedAt);

public class PriceHistoryRecorder(TimeProvider clock)
{
    private readonly List<PriceHistoryRow> _rows = new();

    public void Record(Price price) =>
        _rows.Add(new PriceHistoryRow(price.Sku, (long)(price.Amount * 100m), price.Discounted, clock.GetUtcNow()));

    public IReadOnlyList<PriceHistoryRow> Take()
    {
        var copy = _rows.ToList();
        _rows.Clear();
        return copy;
    }
}
