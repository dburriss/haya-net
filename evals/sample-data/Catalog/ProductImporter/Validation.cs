namespace Shop.Catalog.ProductImporter;

public record RowProblem(string Sku, string Reason);

public class RowRules(CurrencyGate currencies, CategoryMap categories)
{
    private const long MostExpensiveCents = 5_000_000;

    public RowProblem? Check(FeedRow row)
    {
        if (!currencies.Allows(row.Currency)) return new RowProblem(row.Sku, $"Currency {row.Currency} is not sold");
        if (row.PriceCents > MostExpensiveCents) return new RowProblem(row.Sku, "Price above 50,000");
        if (!categories.IsKnown(row.Category)) return new RowProblem(row.Sku, $"Unknown category {row.Category}");
        return null;
    }
}
