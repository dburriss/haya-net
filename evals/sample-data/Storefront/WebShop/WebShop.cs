using System.Net.Http.Json;
using Elastic.Clients.Elasticsearch;
using Haya;

[assembly: App(
    Name = "WebShop",
    Description = "The customer-facing web shop",
    System = "Storefront",
    Repository = "shop/webshop",
    Owner = "Storefront team",
    Technology = ".NET 10",
    Kind = AppKind.WebApp,
    Lifecycle = "production",
    Tier = "1",
    Tags = new[] { "customer-facing", "web" })]

[assembly: Haya.System("Storefront",
    Description = "The customer-facing web shop and shopper app",
    Owner = "Storefront team")]

namespace Shop.Storefront.WebShop;

[Responsibility(Description = "Shows the catalogue and search results")]
[Responsibility(Description = "Runs the basket and checkout journey")]
[Collaborator(
    Direction = Direction.Downstream,
    Technology = ".NET 10",
    Protocol = "HTTPS",
    DataDescription = "Place order",
    Description = "Turns a basket into an order",
    Name = "CheckoutApi",
    System = "Ordering",
    Relationship = Relationship.Internal,
    Repository = "shop/checkoutapi",
    Owner = "Ordering team",
    Responsibilities = new[] { "Validates a checkout" })]
[User("Customer",
    Technology = "",
    Protocol = "",
    DataDescription = "Browses and buys",
    Description = "Shops for products",
    Relationship = Relationship.External,
    Responsibilities = new[] { "Runs the basket and checkout journey" })]
public class WebShop(CatalogApiClient catalog, SearchApiClient search, BasketApiClient basket, CheckoutApiClient checkout, AuthApiClient auth)
{
    private readonly SessionPolicy _sessions = new();
    private readonly CheckoutJourney _journey = new();

    public async Task<CatalogPage> Browse(string category, int page, int size)
    {
        var request = PageRequest.Create(page, size);
        var reply = await catalog.ListProducts(new CatalogListRequest(category, request.Page, request.Size));
        return new CatalogPage(category, request, reply.Items.Select(ProductCard.From).ToList(), reply.Total);
    }

    public async Task<CatalogPage> Search(string text, int page, int size)
    {
        var request = PageRequest.Create(page, size);
        var query = SearchQueryBuilder.Build(text);
        if (query is null) return CatalogPage.Empty(request);

        var hits = await search.Find(query, request);
        return new CatalogPage(null, request, hits.Documents.Select(ProductCard.From).ToList(), hits.Total);
    }

    public async Task<BasketView> AddToBasket(string basketId, string sku, int quantity)
    {
        var summary = await basket.AddLine(new BasketAddRequest(basketId, sku, quantity));
        return BasketView.From(summary);
    }

    public async Task<SignInOutcome> SignIn(string email, string password, DateTimeOffset now)
    {
        var reply = await auth.SignIn(new SignInRequest(SignInRequest.NormaliseEmail(email), password));
        return reply.Succeeded && reply.AccessToken is not null
            ? SignInOutcome.Accepted(_sessions.Start(now), reply.AccessToken)
            : SignInOutcome.Rejected(reply.Message);
    }

    public async Task<CheckoutOutcome> PlaceOrder(string basketId, string paymentToken, SessionState session, DateTimeOffset now)
    {
        if (_sessions.IsExpired(session, now)) return CheckoutOutcome.SignInRequired();

        var summary = await basket.Summary(basketId);
        var blocked = _journey.BlockReason(summary);
        if (blocked is not null) return CheckoutOutcome.Blocked(blocked);

        var reply = await checkout.PlaceOrder(new CheckoutRequest(basketId, paymentToken));
        return reply.OrderId is null
            ? CheckoutOutcome.Failed(reply.Message ?? "Checkout failed")
            : CheckoutOutcome.Placed(reply.OrderId);
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "Node.js",
    Protocol = "HTTPS",
    DataDescription = "Browse products",
    Description = "Serves product data",
    Name = "CatalogApi",
    System = "Catalog",
    Relationship = Relationship.Internal,
    Repository = "shop/catalogapi",
    Owner = "Catalog team")]
public class CatalogApiClient(HttpClient http)
{
    public async Task<CatalogListReply> ListProducts(CatalogListRequest request)
    {
        var category = Uri.EscapeDataString(request.Category);
        return await http.GetFromJsonAsync<CatalogListReply>($"products?category={category}&page={request.Page}&size={request.Size}")
               ?? new CatalogListReply();
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "Elasticsearch",
    Protocol = "HTTPS",
    DataDescription = "Search products",
    Description = "Product search",
    Name = "SearchApi",
    System = "Catalog",
    Relationship = Relationship.Internal,
    Repository = "shop/searchapi",
    Owner = "Catalog team")]
public class SearchApiClient(ElasticsearchClient elastic)
{
    private const string Index = "products";

    public Task<SearchResult<ProductDto>> Find(string query, PageRequest page) =>
        elastic.SearchAsync<ProductDto>(Index, query, page.From, page.Size);
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = ".NET 10",
    Protocol = "HTTPS",
    DataDescription = "Manage basket",
    Description = "Holds a customer's basket",
    Name = "BasketApi",
    System = "Ordering",
    Relationship = Relationship.Internal,
    Repository = "shop/basketapi",
    Owner = "Ordering team")]
public class BasketApiClient(HttpClient http)
{
    public async Task<BasketSummary> AddLine(BasketAddRequest request)
    {
        var response = await http.PostAsJsonAsync($"baskets/{request.BasketId}/lines", request);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<BasketSummary>() ?? new BasketSummary();
    }

    public async Task<BasketSummary> Summary(string basketId) =>
        await http.GetFromJsonAsync<BasketSummary>($"baskets/{basketId}") ?? new BasketSummary();
}

public class CheckoutApiClient(HttpClient http)
{
    public async Task<CheckoutReply> PlaceOrder(CheckoutRequest request)
    {
        var response = await http.PostAsJsonAsync("checkouts", request);
        return await response.Content.ReadFromJsonAsync<CheckoutReply>() ?? new CheckoutReply { Message = "Empty reply" };
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "Keycloak",
    Protocol = "HTTPS",
    DataDescription = "Sign in",
    Description = "Signs customers in",
    Name = "AuthApi",
    System = "Identity",
    Relationship = Relationship.Internal,
    Repository = "shop/authapi",
    Owner = "Identity team")]
public class AuthApiClient(HttpClient http)
{
    public async Task<SignInReply> SignIn(SignInRequest request)
    {
        var response = await http.PostAsJsonAsync("sessions", request);
        return await response.Content.ReadFromJsonAsync<SignInReply>() ?? new SignInReply { Message = "No answer from sign-in" };
    }
}

public class Customer
{
    public string Email { get; init; } = "";
    public string DisplayName { get; init; } = "";

    public string Greeting => $"Welcome back, {DisplayName}";
}
