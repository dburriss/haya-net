using System.Net.Http.Json;
using Grpc.Net.Client;
using Haya;
using MongoDB.Driver;

[assembly: Haya.System("Catalog",
    Description = "Holds the product data and stock levels the shop sells from",
    Owner = "Catalog team")]

[assembly: App(
    Name = "CatalogApi",
    Description = "Serves product data",
    System = "Catalog",
    Repository = "shop/catalogapi",
    Owner = "Catalog team",
    Technology = ".NET 10",
    Kind = AppKind.Api,
    Lifecycle = "production",
    Tier = "1",
    Tags = new[] { "catalog", "customer-facing" })]

namespace Shop.Catalog.CatalogApi;

[Responsibility(Description = "Serves products and categories")]
[User("Shopping Assistant",
    Kind = AppKind.Agent,
    Technology = "LLM",
    Protocol = "HTTPS",
    DataDescription = "Looks up products",
    Description = "A partner's LLM assistant that answers shoppers' product questions",
    Relationship = Relationship.External,
    Responsibilities = new[] { "Serves products and categories" })]
public class CatalogApi(CatalogDbClient catalogDb, ProductQuery products)
{
    public async Task<ProductView?> GetProduct(string id)
    {
        var found = await catalogDb.ReadProducts(new CatalogDbRequest { Id = id });
        if (found.Count == 0) return null;

        var views = await products.Enrich(found, found[0].Currency);
        return views[0];
    }

    public async Task<CategoryPage> ListCategory(string category, int page = 1, int? pageSize = null)
    {
        var size = Paging.Clamp(pageSize);
        var number = Math.Max(page, 1);
        var rows = await catalogDb.ReadProducts(new CatalogDbRequest
        {
            Category = category,
            Skip = (number - 1) * size,
            Limit = size
        });

        var views = await products.Enrich(rows, "EUR");

        // A product nobody has priced is left out of listings. Opening it directly still works.
        var visible = views.Where(v => v.Price is not null).ToList();
        return new CategoryPage(category, number, size, visible);
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "MongoDB",
    Protocol = "MongoDB",
    DataDescription = "Read products",
    Description = "Store for products",
    Name = "CatalogDb",
    System = "Catalog",
    Relationship = Relationship.Internal,
    Repository = "shop/catalogdb",
    Owner = "Catalog team")]
public class CatalogDbClient(IMongoDatabase db)
{
    public async Task<IReadOnlyList<Product>> ReadProducts(CatalogDbRequest request)
    {
        var collection = db.GetCollection<Product>("products");
        if (request.Id is not null)
        {
            var one = await collection.FindOneAsync(new Dictionary<string, object?> { ["_id"] = request.Id });
            return one is null ? Array.Empty<Product>() : new[] { one };
        }

        var filter = new Dictionary<string, object?> { ["category"] = request.Category, ["discontinuedAt"] = null };
        return await collection.FindAsync(filter, request.Skip, request.Limit);
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "Node.js",
    Protocol = "gRPC",
    DataDescription = "Prices",
    Description = "Works out the price of a product or basket",
    Name = "PricingService",
    System = "Catalog",
    Relationship = Relationship.Internal,
    Repository = "shop/pricingservice",
    Owner = "Catalog team",
    Responsibilities = new[] { "Applies pricing rules to prices" })]
public class PricingServiceClient(GrpcChannel channel)
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(1);

    public Task<PricingServiceResponse> Prices(PricingServiceRequest request) =>
        channel.UnaryAsync<PricingServiceRequest, PricingServiceResponse>("pricing.Pricing/PriceBasket", request, Deadline);
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = ".NET 10",
    Protocol = "HTTPS",
    DataDescription = "Availability",
    Description = "Reports what is in stock",
    Name = "StockLevels",
    System = "Warehouse",
    Relationship = Relationship.Internal,
    Repository = "shop/stocklevels",
    Owner = "Warehouse team",
    Responsibilities = new[] { "Reports stock levels" })]
public class StockLevelsClient(HttpClient http)
{
    // The warehouse answers slowly under load. A product page is not worth waiting for it.
    private static readonly TimeSpan Patience = TimeSpan.FromMilliseconds(400);

    public async Task<StockLevelsResponse> Availability(StockLevelsRequest request)
    {
        using var cts = new CancellationTokenSource(Patience);
        try
        {
            var skus = string.Join(',', request.Skus.Select(Uri.EscapeDataString));
            return await http.GetFromJsonAsync<StockLevelsResponse>($"/stock?skus={skus}", cts.Token)
                   ?? new StockLevelsResponse();
        }
        catch (OperationCanceledException)
        {
            throw new TimeoutException("The warehouse did not answer in time");
        }
    }
}
