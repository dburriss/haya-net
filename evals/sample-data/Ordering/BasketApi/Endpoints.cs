namespace Shop.Ordering.BasketApi;

public record AddLineBody(string Sku, int Quantity);

public record ProblemBody(string Title, int Status, string? Detail);

public record Route(string Method, string Pattern, Func<RouteContext, Task<EndpointResult>> Handler);

public class RouteContext
{
    public Dictionary<string, string> Values { get; init; } = new();
    public string? Body { get; init; }
    public string? CustomerId { get; init; }
}

public record EndpointResult(int Status, object? Payload)
{
    public static EndpointResult Ok(object payload) => new(200, payload);
    public static EndpointResult NotFound() => new(404, new ProblemBody("Basket not found", 404, null));
    public static EndpointResult Unprocessable(string reason) => new(422, new ProblemBody("Basket rule broken", 422, reason));
}

/// <summary>Maps HTTP routes onto the basket entry class. The host picks these up; nothing else calls them.</summary>
public static class BasketEndpoints
{
    public static IReadOnlyList<Route> Map(BasketApi basketApi) => new[]
    {
        new Route("GET", "/baskets/{id}", async ctx =>
        {
            var basket = await basketApi.GetBasket(ctx.Values["id"]);
            return basket is null ? EndpointResult.NotFound() : EndpointResult.Ok(BasketViewMapper.ToView(basket));
        }),
        new Route("POST", "/baskets/{id}/lines", async ctx =>
        {
            var body = System.Text.Json.JsonSerializer.Deserialize<AddLineBody>(ctx.Body ?? "{}");
            if (body is null) return EndpointResult.Unprocessable("The request body is required");
            try
            {
                var basket = await basketApi.AddLine(ctx.Values["id"], body.Sku, body.Quantity);
                return EndpointResult.Ok(BasketViewMapper.ToView(basket));
            }
            catch (ArgumentException e)
            {
                return EndpointResult.Unprocessable(e.Message);
            }
        })
    };

    public static Route? Match(IEnumerable<Route> routes, string method, string path) =>
        routes.FirstOrDefault(r => r.Method == method && RouteMatcher.IsMatch(r.Pattern, path));
}

public static class RouteMatcher
{
    public static bool IsMatch(string pattern, string path)
    {
        var p = pattern.Trim('/').Split('/');
        var s = path.Trim('/').Split('/');
        if (p.Length != s.Length) return false;
        return p.Zip(s).All(pair => pair.First.StartsWith('{') || string.Equals(pair.First, pair.Second, StringComparison.OrdinalIgnoreCase));
    }

    public static Dictionary<string, string> Extract(string pattern, string path)
    {
        var p = pattern.Trim('/').Split('/');
        var s = path.Trim('/').Split('/');
        var values = new Dictionary<string, string>();
        for (var i = 0; i < p.Length && i < s.Length; i++)
            if (p[i].StartsWith('{')) values[p[i].Trim('{', '}')] = s[i];
        return values;
    }
}
