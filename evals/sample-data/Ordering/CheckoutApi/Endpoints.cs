namespace Shop.Ordering.CheckoutApi;

public record CheckoutBody(string BasketId, string PaymentToken);

public record CheckoutResponse(string Status, string? OrderId, string? Message, string? OrderNumberHint);

public record ApiRoute(string Method, string Path, Func<string, Task<(int Status, CheckoutResponse Body)>> Handler);

/// <summary>Maps the checkout HTTP surface onto the entry class.</summary>
public static class CheckoutEndpoints
{
    public static ApiRoute Map(CheckoutApi checkoutApi) =>
        new("POST", "/checkout", async raw =>
        {
            var body = System.Text.Json.JsonSerializer.Deserialize<CheckoutBody>(raw);
            if (body is null) return (400, new CheckoutResponse("Invalid", null, "Body required", null));

            var result = await checkoutApi.Checkout(body.BasketId, body.PaymentToken);
            return (StatusFor(result.Status), ResponseMapper.ToResponse(result));
        });

    public static int StatusFor(CheckoutStatus status) => status switch
    {
        CheckoutStatus.Completed => 201,
        CheckoutStatus.NeedsStepUp => 402,
        CheckoutStatus.Declined => 409,
        _ => 400
    };
}

public static class ResponseMapper
{
    public static CheckoutResponse ToResponse(CheckoutResult result) =>
        new(result.Status.ToString(), result.OrderId, result.Message, result.OrderId is null ? null : result.OrderId[..Math.Min(8, result.OrderId.Length)]);

    public static string Describe(CheckoutResult result) =>
        result.Status == CheckoutStatus.Completed ? $"order {result.OrderId}" : $"{result.Status}: {result.Message}";
}

/// <summary>Order summaries shown on the confirmation page.</summary>
public record OrderView(string OrderId, string Status, string TotalFormatted);

public record OrderSummary(string OrderId, long AmountCents, string Currency);

public record OrderSnapshot(string OrderId, long AmountCents, DateTimeOffset PlacedAt);

public static class CentsFormat
{
    public static string Euro(long cents) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{cents / 100m:0.00}");

    public static long FromDecimal(decimal amount) => (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero);
}
