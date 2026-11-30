namespace Shop.Storefront.WebShop;

public record HttpResult(int Status, object? Body);

/// <summary>Thin adapters from route handlers to <see cref="WebShop"/>. Parsing and error translation only.</summary>
public static class WebShopEndpoints
{
    public static async Task<HttpResult> GetCatalog(WebShop shop, string category, int? page, int? size)
    {
        try
        {
            var result = await shop.Browse(category, page ?? 1, size ?? PageRequest.DefaultSize);
            StorefrontTelemetry.PagesRendered.Add(1);
            return new HttpResult(200, result);
        }
        catch (Exception ex)
        {
            var problem = ErrorTranslator.ToProblem(ex);
            return new HttpResult(problem.Status, problem);
        }
    }

    public static async Task<HttpResult> GetSearch(WebShop shop, string? q, int? page, int? size)
    {
        var result = await shop.Search(q ?? "", page ?? 1, size ?? PageRequest.DefaultSize);
        return new HttpResult(200, result);
    }

    public static async Task<HttpResult> PostBasketLine(WebShop shop, string basketId, BasketAddRequest body)
    {
        var verdict = new BasketLineValidator().Validate(body);
        if (!verdict.IsValid) return new HttpResult(422, verdict.Failures);

        var view = await shop.AddToBasket(basketId, body.Sku, body.Quantity);
        StorefrontTelemetry.BasketAdds.Add(body.Quantity);
        return new HttpResult(200, view);
    }

    public static async Task<HttpResult> PostCheckout(WebShop shop, string basketId, string? paymentToken, SessionState session, DateTimeOffset now)
    {
        var verdict = new PaymentTokenValidator().Validate(paymentToken);
        if (!verdict.IsValid) return new HttpResult(422, verdict.Failures);

        var outcome = await shop.PlaceOrder(basketId, paymentToken!, session, now);
        if (outcome.Status == "blocked") StorefrontTelemetry.CheckoutsBlocked.Add(1);
        return new HttpResult(outcome.Status == "placed" ? 201 : 409, outcome);
    }
}
