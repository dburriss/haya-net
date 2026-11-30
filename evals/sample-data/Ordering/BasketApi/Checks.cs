namespace Shop.Ordering.BasketApi;

/// <summary>Rules about a single line that go beyond counting products.</summary>
public interface ILineRule
{
    ValidationResult Check(Basket basket, string sku, int quantity);
}

public class SkuFormatRule : ILineRule
{
    private const int MaxLength = 24;

    public ValidationResult Check(Basket basket, string sku, int quantity) =>
        sku.Length > MaxLength || sku.Any(c => !char.IsLetterOrDigit(c) && c != '-')
            ? ValidationResult.Fail("The sku is not valid")
            : ValidationResult.Ok;
}

public class CurrencyMatchRule(string expected) : ILineRule
{
    public ValidationResult Check(Basket basket, string sku, int quantity) =>
        basket.Currency == expected ? ValidationResult.Ok : ValidationResult.Fail($"This basket is in {basket.Currency}, not {expected}");
}

public class LineNoteRule(BasketOptions options)
{
    public ValidationResult Check(string? note) =>
        note is { Length: > 0 } && note.Length > options.MaxLineNoteLength
            ? ValidationResult.Fail($"A note is at most {options.MaxLineNoteLength} characters")
            : ValidationResult.Ok;
}

public class MinimumValueRule(BasketOptions options)
{
    public ValidationResult CanCheckout(Basket basket) =>
        basket.Total().Amount < options.MinimumOrderValue
            ? ValidationResult.Fail($"The smallest order is {options.MinimumOrderValue:0.00} {basket.Currency}")
            : ValidationResult.Ok;
}

public class RuleChain(IEnumerable<ILineRule> rules)
{
    public ValidationResult Run(Basket basket, string sku, int quantity)
    {
        foreach (var rule in rules)
        {
            var verdict = rule.Check(basket, sku, quantity);
            if (!verdict.IsValid) return verdict;
        }
        return ValidationResult.Ok;
    }
}
