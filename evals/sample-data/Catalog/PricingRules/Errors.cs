namespace Shop.Catalog.PricingRules;

public class RuleException(string message) : Exception(message);

public class RuleRejectedException(string sku, string reason) : RuleException($"{sku}: {reason}")
{
    public string Sku { get; } = sku;
}

public class BatchRejectedException(IReadOnlyList<string> errors) : RuleException($"{errors.Count} problems in the upload")
{
    public IReadOnlyList<string> Errors { get; } = errors;
}
