using System.Net.Http.Json;
using Haya;

[assembly: App(
    Name = "PricingService",
    Description = "Works out the price of a product or basket",
    System = "Catalog",
    Repository = "shop/pricingservice",
    Owner = "Catalog team",
    Technology = ".NET 10",
    Kind = AppKind.Service,
    Lifecycle = "production",
    Tier = "1",
    Tags = new[] { "pricing" })]

namespace Shop.Catalog.PricingService;

[Responsibility(Description = "Applies pricing rules to prices")]
public class PricingService(PricingRulesClient pricingRules)
{
    // Rules change a few times a day. Asking for them on every basket would only load the rules service.
    private static readonly TimeSpan Freshness = TimeSpan.FromSeconds(90);
    private const int MaxSkusPerRequest = 100;

    private readonly PriceCalculator _calculator = new(new DiscountPolicy());
    private IReadOnlyList<PriceRuleDto> _rules = Array.Empty<PriceRuleDto>();
    private DateTimeOffset _loadedAt = DateTimeOffset.MinValue;

    public async Task<Price?> Price(string sku)
    {
        var rules = await CurrentRules();
        return _calculator.Calculate(sku, rules, DateTimeOffset.UtcNow);
    }

    public async Task<PricingServiceResponse> PriceBasket(PricingServiceRequest request)
    {
        if (request.Skus.Count > MaxSkusPerRequest)
            throw new ArgumentException($"At most {MaxSkusPerRequest} skus can be priced at once");

        var rules = await CurrentRules();
        var now = DateTimeOffset.UtcNow;
        var items = new List<PricedItem>();
        foreach (var sku in request.Skus.Distinct())
        {
            var price = _calculator.Calculate(sku, rules, now);
            if (price is not null) items.Add(new PricedItem { Sku = sku, Price = price.Amount });
        }
        return new PricingServiceResponse { Currency = request.Currency, Items = items };
    }

    private async Task<IReadOnlyList<PriceRuleDto>> CurrentRules()
    {
        if (DateTimeOffset.UtcNow - _loadedAt < Freshness) return _rules;

        _rules = await pricingRules.LoadRules(new PricingRulesRequest { AsOf = DateTimeOffset.UtcNow });
        _loadedAt = DateTimeOffset.UtcNow;
        return _rules;
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "Node.js",
    Protocol = "HTTPS",
    DataDescription = "Load rules",
    Description = "Holds the pricing rules",
    Name = "PricingRules",
    System = "Catalog",
    Relationship = Relationship.Internal,
    Repository = "shop/pricingrules",
    Owner = "Catalog team")]
public class PricingRulesClient(HttpClient http)
{
    public async Task<IReadOnlyList<PriceRuleDto>> LoadRules(PricingRulesRequest request)
    {
        var url = $"/rules?asOf={Uri.EscapeDataString(request.AsOf.ToString("O"))}";
        return await http.GetFromJsonAsync<List<PriceRuleDto>>(url) ?? new List<PriceRuleDto>();
    }
}
