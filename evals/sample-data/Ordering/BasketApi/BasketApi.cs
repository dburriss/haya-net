using Grpc.Net.Client;
using Haya;
using StackExchange.Redis;

[assembly: App(
    Name = "BasketApi",
    Description = "Holds a customer's basket",
    System = "Ordering",
    Repository = "shop/basketapi",
    Owner = "Ordering team",
    Technology = ".NET 10",
    Kind = AppKind.Api,
    Lifecycle = "production",
    Tier = "1",
    Tags = new[] { "customer-facing", "checkout" })]

[assembly: Haya.System("Ordering",
    Description = "Takes customer orders from checkout to a paid, shippable order",
    Owner = "Ordering team")]

namespace Shop.Ordering.BasketApi;

[Responsibility(Description = "Adds, changes and prices basket lines")]
public class BasketApi(PricingServiceClient pricingService, BasketCacheClient basketCache)
{
    private readonly BasketRules _rules = new(new BasketLimits());

    public async Task<Basket> AddLine(string basketId, string sku, int quantity)
    {
        var basket = await GetBasket(basketId) ?? new Basket(basketId, "EUR");
        var verdict = _rules.CanAdd(basket, sku, quantity);
        if (!verdict.IsValid) throw new ArgumentException(verdict.Reason);

        var existing = basket.Lines.FirstOrDefault(l => l.Sku == sku);
        var line = new BasketLine(sku, (existing?.Quantity ?? 0) + quantity, existing?.UnitPrice ?? Money.Zero(basket.Currency));
        basket.Put(line);

        await PriceLines(basket);
        await basketCache.CacheBaskets(new BasketCacheRequest { BasketId = basketId, Payload = BasketMapper.ToJson(basket) });
        return basket;
    }

    public async Task<Basket?> GetBasket(string basketId)
    {
        var json = await basketCache.Load(basketId);
        return json is null ? null : BasketMapper.FromJson(json);
    }

    // When the pricing service is slow, the basket keeps the price it already had and the line is flagged stale.
    private async Task PriceLines(Basket basket)
    {
        try
        {
            var response = await pricingService.PriceBasket(new PricingServiceRequest
            {
                Currency = basket.Currency,
                Skus = basket.Lines.Select(l => l.Sku).ToList()
            });
            foreach (var item in response.Items)
            {
                var line = basket.Lines.First(l => l.Sku == item.Sku);
                basket.Put(line with { UnitPrice = new Money(item.Price, basket.Currency), Stale = false });
            }
        }
        catch (TimeoutException)
        {
            foreach (var line in basket.Lines.ToList())
                basket.Put(line with { Stale = true });
        }
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "Node.js",
    Protocol = "gRPC",
    DataDescription = "Price basket",
    Description = "Works out the price of a product or basket",
    Name = "PricingService",
    System = "Catalog",
    Relationship = Relationship.Internal,
    Repository = "shop/pricingservice",
    Owner = "Catalog team")]
public class PricingServiceClient(GrpcChannel channel)
{
    private static readonly TimeSpan Deadline = TimeSpan.FromMilliseconds(800);

    public async Task<PricingServiceResponse> PriceBasket(PricingServiceRequest request)
    {
        try
        {
            using var cts = new CancellationTokenSource(Deadline);
            return await channel.UnaryAsync<PricingServiceRequest, PricingServiceResponse>("pricing.Pricing/PriceBasket", request, Deadline, cts.Token);
        }
        catch (OperationCanceledException)
        {
            throw new TimeoutException("Pricing did not answer within the deadline");
        }
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "Redis",
    Protocol = "Redis",
    DataDescription = "Cache baskets",
    Description = "Fast storage for active baskets",
    Name = "BasketCache",
    System = "Ordering",
    Relationship = Relationship.Internal,
    Repository = "shop/basketcache",
    Owner = "Ordering team")]
public class BasketCacheClient(IConnectionMultiplexer redis)
{
    // Every write pushes the expiry out again, so only baskets nobody touched for three days are dropped.
    private static readonly TimeSpan AbandonAfter = TimeSpan.FromHours(72);

    private static string KeyFor(string basketId) => $"basket:{basketId}";

    public Task CacheBaskets(BasketCacheRequest request) =>
        redis.GetDatabase().StringSetAsync(KeyFor(request.BasketId), request.Payload ?? "{}", AbandonAfter);

    public Task<string?> Load(string basketId) => redis.GetDatabase().StringGetAsync(KeyFor(basketId));
}
