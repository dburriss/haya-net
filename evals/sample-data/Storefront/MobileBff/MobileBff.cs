using System.Net.Http.Json;
using Haya;

[assembly: Meta(
    AppName = "MobileBff",
    Description = "Backend for the mobile apps",
    System = "Storefront",
    Repository = "shop/mobilebff",
    Owner = "Storefront team",
    Technology = ".NET 10",
    Kind = AppKind.Api,
    Lifecycle = "production",
    Tier = "1")]

namespace Shop.Storefront.MobileBff;

[Responsibility(Description = "Shapes catalogue, order and sign-in data for the mobile apps")]
public class MobileBff(CatalogApiClient catalog, CheckoutApiClient checkout, AuthApiClient auth, OrderTrackingClient tracking)
{
    private readonly ProductSummaryCache _cache = new();
    private readonly TokenSession _tokens = new();

    public async Task<IReadOnlyList<MobileProductSummary>> ProductSummaries(string category, DateTimeOffset now)
    {
        if (_cache.TryGet(category, now, out var cached)) return cached;

        var reply = await catalog.ListProducts(new CatalogListRequest(category, 1, 50));
        var summaries = reply.Items.Select(MobileProductSummary.From).ToList();
        _cache.Put(category, summaries, now);
        return summaries;
    }

    public async Task<MobileSession?> SignIn(string email, string password, DateTimeOffset now)
    {
        var reply = await auth.SignIn(new SignInRequest(email.Trim().ToLowerInvariant(), password));
        return reply.AccessToken is null || reply.RefreshToken is null
            ? null
            : _tokens.Issue(reply.AccessToken, reply.RefreshToken, now, reply.ExpiresInSeconds);
    }

    public async Task<MobileSession> EnsureFresh(MobileSession session, DateTimeOffset now)
    {
        if (!_tokens.NeedsRefresh(session, now)) return session;

        var reply = await auth.Refresh(new RefreshRequest(session.RefreshToken));
        return reply.AccessToken is null || reply.RefreshToken is null
            ? _tokens.Lapse(session, now)
            : _tokens.Issue(reply.AccessToken, reply.RefreshToken, now, reply.ExpiresInSeconds);
    }

    public async Task<OrderPlacement> PlaceOrder(string basketId, string paymentToken, MobileSession session, DateTimeOffset now)
    {
        if (_tokens.IsLapsed(session, now)) return OrderPlacement.Refused("Your session has ended, please sign in");

        var reply = await checkout.PlaceOrder(new CheckoutRequest(basketId, paymentToken));
        return reply.OrderId is null
            ? OrderPlacement.Refused(reply.Message ?? "Order was not placed")
            : OrderPlacement.Placed(reply.OrderId);
    }

    public async Task<ParcelView> TrackParcel(string orderId)
    {
        var status = await tracking.Status(orderId);
        return new ParcelView(orderId, status.Stage, status.EtaDate ?? "unknown");
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "Node.js",
    Protocol = "HTTPS",
    DataDescription = "Product data",
    Description = "Serves product data",
    AppName = "CatalogApi",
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
    Technology = ".NET 10",
    Protocol = "HTTPS",
    DataDescription = "Place order",
    Description = "Turns a basket into an order",
    AppName = "CheckoutApi",
    System = "Ordering",
    Relationship = Relationship.Internal,
    Repository = "shop/checkoutapi",
    Owner = "Ordering team")]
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
    AppName = "AuthApi",
    System = "Identity",
    Relationship = Relationship.Internal,
    Repository = "shop/authapi",
    Owner = "Identity team")]
public class AuthApiClient(HttpClient http)
{
    public async Task<SignInReply> SignIn(SignInRequest request)
    {
        var response = await http.PostAsJsonAsync("sessions", request);
        return await response.Content.ReadFromJsonAsync<SignInReply>() ?? new SignInReply();
    }

    public async Task<SignInReply> Refresh(RefreshRequest request)
    {
        var response = await http.PostAsJsonAsync("sessions/refresh", request);
        return await response.Content.ReadFromJsonAsync<SignInReply>() ?? new SignInReply();
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = ".NET 10",
    Protocol = "HTTPS",
    DataDescription = "Track parcel",
    Description = "Tells customers where their parcel is",
    AppName = "OrderTracking",
    System = "Shipping",
    Relationship = Relationship.Internal,
    Repository = "shop/ordertracking",
    Owner = "Shipping team")]
public class OrderTrackingClient(HttpClient http)
{
    public async Task<ParcelStatusReply> Status(string orderId) =>
        await http.GetFromJsonAsync<ParcelStatusReply>($"parcels/{Uri.EscapeDataString(orderId)}") ?? new ParcelStatusReply();
}

[Collaborator(
    Direction = Direction.Upstream,
    Technology = "",
    Protocol = "",
    DataDescription = "Browses and buys",
    Description = "Shops for products",
    AppName = "Customer",
    Relationship = Relationship.External,
    Kind = AppKind.Person)]
public class Customer
{
    public string Email { get; init; } = "";
    public string DisplayName { get; init; } = "";

    public string Greeting => $"Welcome back, {DisplayName}";
}
