namespace Shop.Ordering.BasketApi;

public class BasketLimits
{
    public int MaxDistinctSkus { get; init; } = 40;
    public int MaxUnitsPerSku { get; init; } = 12;
}

public record ValidationResult(bool IsValid, string? Reason)
{
    public static readonly ValidationResult Ok = new(true, null);
    public static ValidationResult Fail(string reason) => new(false, reason);
}

public class BasketRules(BasketLimits limits)
{
    public ValidationResult CanAdd(Basket basket, string sku, int quantity)
    {
        if (string.IsNullOrWhiteSpace(sku)) return ValidationResult.Fail("A sku is required");
        if (quantity <= 0) return ValidationResult.Fail("Quantity must be positive");

        var existing = basket.Lines.FirstOrDefault(l => l.Sku == sku);
        if (existing is null && basket.Lines.Count >= limits.MaxDistinctSkus)
            return ValidationResult.Fail($"A basket holds at most {limits.MaxDistinctSkus} different products");

        var total = (existing?.Quantity ?? 0) + quantity;
        if (total > limits.MaxUnitsPerSku)
            return ValidationResult.Fail($"At most {limits.MaxUnitsPerSku} units of one product");

        return ValidationResult.Ok;
    }
}
