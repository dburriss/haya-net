namespace Shop.Catalog.PricingService;

public class RequestChecks(CurrencyOptions currencies)
{
    private const int LongestSku = 40;

    public IReadOnlyList<string> Problems(PricingServiceRequest request)
    {
        var problems = new List<string>();
        if (request.Skus.Count == 0) problems.Add("At least one sku is required");
        if (!currencies.Rates.ContainsKey(request.Currency.ToUpperInvariant())) problems.Add($"Unknown currency {request.Currency}");
        problems.AddRange(request.Skus.Where(s => s.Length > LongestSku || s.Any(char.IsWhiteSpace)).Select(s => $"Not a sku: '{s}'"));
        return problems;
    }
}
