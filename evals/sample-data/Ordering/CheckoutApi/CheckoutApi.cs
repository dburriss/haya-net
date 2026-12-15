using System.Net.Http.Json;
using Haya;

[assembly: App(
    Name = "CheckoutApi",
    Description = "Turns a basket into an order",
    System = "Ordering",
    Repository = "shop/checkoutapi",
    Owner = "Ordering team",
    Technology = ".NET 10",
    Kind = AppKind.Api,
    Lifecycle = "production",
    Tier = "1",
    Tags = new[] { "checkout", "payments", "customer-facing" })]

namespace Shop.Ordering.CheckoutApi;

[Responsibility(Description = "Validates a checkout", Tags = new[] { "payments" })]
[Responsibility(Description = "Coordinates payment and the fraud check")]
public class CheckoutApi(OrderServiceClient orderService, CheckoutHandler checkout)
{
    private readonly CheckoutValidator _validator = new();

    public async Task<CheckoutResult> Checkout(string basketId, string paymentToken)
    {
        var problem = _validator.Validate(basketId, paymentToken);
        if (problem is not null) return CheckoutResult.Invalid(problem);

        var quote = await orderService.Quote(basketId);
        problem = _validator.ValidateAmount(quote.AmountCents);
        if (problem is not null) return CheckoutResult.Invalid(problem);

        var (stop, reference) = await checkout.Run(new CheckoutRequest(basketId, paymentToken, quote.AmountCents));
        if (stop is not null) return stop;

        var order = await orderService.CreateOrder(new OrderServiceRequest { BasketId = basketId, PaymentReference = reference });
        return CheckoutResult.Completed(order.OrderId);
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = ".NET 10",
    Protocol = "HTTPS",
    DataDescription = "Create order",
    Description = "Owns the lifecycle of an order",
    Name = "OrderService",
    System = "Ordering",
    Relationship = Relationship.Internal,
    Repository = "shop/orderservice",
    Owner = "Ordering team",
    Responsibilities = new[] { "Creates and updates orders" })]
public class OrderServiceClient(HttpClient http)
{
    public async Task<OrderServiceQuote> Quote(string basketId) =>
        await http.GetFromJsonAsync<OrderServiceQuote>($"baskets/{basketId}/quote") ?? new OrderServiceQuote();

    public async Task<OrderServiceReply> CreateOrder(OrderServiceRequest request)
    {
        var response = await http.PostAsJsonAsync("orders", request);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<OrderServiceReply>() ?? throw new InvalidOperationException("Empty order reply");
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = ".NET 10",
    Protocol = "HTTPS",
    DataDescription = "Request payment",
    Description = "Entry point for taking payments",
    Name = "PaymentsApi",
    System = "Billing",
    Relationship = Relationship.Internal,
    Repository = "shop/paymentsapi",
    Owner = "Billing team",
    Responsibilities = new[] { "Accepts payment requests" })]
public class PaymentsApiClient(HttpClient http) : IPaymentPort
{
    private const int MaxAttempts = 3;

    public Task<PaymentOutcome> Charge(CheckoutRequest request) =>
        RequestPayment(new PaymentsApiRequest
        {
            Token = request.PaymentToken,
            AmountCents = request.AmountCents,
            // The same key on every attempt, so a retry can never charge twice.
            IdempotencyKey = $"chk-{request.BasketId}"
        });

    public async Task<PaymentOutcome> RequestPayment(PaymentsApiRequest request)
    {
        for (var attempt = 1; ; attempt++)
        {
            var response = await http.PostAsJsonAsync("payments", request);
            var transient = (int)response.StatusCode is 502 or 503 or 504;
            if (transient && attempt < MaxAttempts)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(200 * Math.Pow(2, attempt - 1)));
                continue;
            }

            var reply = await response.Content.ReadFromJsonAsync<PaymentsApiReply>();
            return new PaymentOutcome(reply?.Authorised ?? false, reply?.Reference, reply?.FailureCode ?? (response.IsSuccessStatusCode ? null : "gateway_error"));
        }
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "Node.js",
    Protocol = "HTTPS",
    DataDescription = "Score order",
    Description = "Scores orders for fraud risk",
    Name = "FraudCheck",
    System = "Billing",
    Relationship = Relationship.Internal,
    Repository = "shop/fraudcheck",
    Owner = "Billing team",
    Responsibilities = new[] { "Returns a fraud score for an order" })]
public class FraudCheckClient(HttpClient http)
{
    public async Task<FraudCheckReply> ScoreOrder(FraudCheckRequest request)
    {
        var response = await http.PostAsJsonAsync("score", request);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<FraudCheckReply>() ?? new FraudCheckReply();
    }
}
