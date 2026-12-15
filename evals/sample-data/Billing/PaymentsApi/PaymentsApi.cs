using System.Net.Http.Json;
using Haya;

[assembly: App(
    Name = "PaymentsApi",
    Description = "Entry point for taking payments",
    System = "Billing",
    Repository = "shop/paymentsapi",
    Owner = "Billing team",
    Technology = ".NET 10",
    Kind = AppKind.Api,
    Lifecycle = "production",
    Tier = "1",
    Tags = new[] { "payments", "pci", "customer-facing" })]

[assembly: Haya.System("Billing",
    Description = "Takes card payments, raises invoices and issues refunds",
    Owner = "Billing team")]

namespace Shop.Billing.PaymentsApi;

[Responsibility(Description = "Accepts payment requests", Tags = new[] { "card-data", "pci" })]
public class PaymentsApi(PaymentGatewayClient paymentGateway, VisaClient visa)
{
    private readonly PaymentValidator _validator = new();
    private readonly ReplayCache _replays = new();

    /// <summary>Entry point for POST /payments. The order reference travels in the idempotency key (`chk-{basketId}`).</summary>
    public Task<PaymentResult> Handle(PaymentRequest request) =>
        TakePayment(OrderReference.From(request.IdempotencyKey), request.AmountCents, request.Token, request.IdempotencyKey);

    public async Task<PaymentResult> TakePayment(string orderId, long amountInCents, string token, string idempotencyKey)
    {
        var now = DateTimeOffset.UtcNow;
        var earlier = _replays.Find(idempotencyKey, now);
        if (earlier is not null) return earlier;

        var problem = _validator.Validate(token, amountInCents);
        if (problem is not null) return Remember(idempotencyKey, now, PaymentResult.Declined(problem));

        if (PaymentLimits.NeedsAuthentication(amountInCents))
        {
            var check = await visa.CardNetwork(new VisaRequest { Operation = "enrolment-check", Token = token, Amount = Money.Decimal(amountInCents) });
            if (!check.Authenticated) return Remember(idempotencyKey, now, PaymentResult.Declined("authentication_required"));
        }

        try
        {
            var reply = await paymentGateway.Authorise(new PaymentGatewayRequest { OrderId = orderId, Token = token, AmountCents = amountInCents });
            var result = reply.Approved
                ? PaymentResult.Approved(reply.AuthorisationId!)
                : PaymentResult.Declined(reply.DeclineCode ?? "declined");
            return Remember(idempotencyKey, now, result);
        }
        catch (HttpRequestException)
        {
            // Not remembered: the caller's retry must reach the gateway again instead of replaying the failure.
            return PaymentResult.Declined("gateway_error");
        }
    }

    private PaymentResult Remember(string key, DateTimeOffset now, PaymentResult result)
    {
        _replays.Store(key, now, result);
        return result;
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = ".NET 10",
    Protocol = "HTTPS",
    DataDescription = "Authorise",
    Description = "Talks to card networks and providers",
    Name = "PaymentGateway",
    System = "Billing",
    Relationship = Relationship.Internal,
    Repository = "shop/paymentgateway",
    Owner = "Billing team",
    Responsibilities = new[] { "Authorises and captures card payments" })]
public class PaymentGatewayClient(HttpClient http)
{
    public async Task<PaymentGatewayReply> Authorise(PaymentGatewayRequest request)
    {
        var response = await http.PostAsJsonAsync("authorisations", request);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<PaymentGatewayReply>() ?? new PaymentGatewayReply();
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Protocol = "HTTPS",
    DataDescription = "Card network",
    Description = "Card network",
    System = "Visa",
    Relationship = Relationship.External)]
public class VisaClient(HttpClient http)
{
    public async Task<VisaReply> CardNetwork(VisaRequest request)
    {
        var response = await http.PostAsJsonAsync("checks", request);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<VisaReply>() ?? new VisaReply();
    }
}
