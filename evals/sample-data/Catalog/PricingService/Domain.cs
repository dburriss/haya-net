namespace Shop.Catalog.PricingService;

public enum RuleKind
{
    Base,
    Promotion
}

/// <summary>A price rule as published by the rules service. Value is cents for a Base rule and a percentage for a Promotion.</summary>
public record PriceRuleDto(string Sku, RuleKind Kind, long Value, DateTimeOffset ValidFrom, DateTimeOffset ValidUntil)
{
    public bool IsActive(DateTimeOffset at) => ValidFrom <= at && at < ValidUntil;
}

public record Price(string Sku, decimal Amount, bool Discounted);
