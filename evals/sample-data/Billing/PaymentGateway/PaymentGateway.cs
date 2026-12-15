using System.Net.Http.Json;
using Grpc.Net.Client;
using Haya;

[assembly: App(
    Name = "PaymentGateway",
    Description = "Talks to card networks and providers",
    System = "Billing",
    Repository = "shop/paymentgateway",
    Owner = "Billing team",
    Technology = ".NET 10",
    Kind = AppKind.Service,
    Lifecycle = "production",
    Tier = "1",
    Tags = new[] { "payments", "pci", "external-integration" })]

namespace Shop.Billing.PaymentGateway;

[Responsibility(Description = "Authorises and captures card payments")]
[Responsibility(Description = "Refunds charges")]
public class PaymentGateway(CardRouter router, LedgerServiceClient ledgerService)
{
    public Task<Authorisation> Authorise(string orderId, long amountInCents) =>
        router.Authorise(orderId, amountInCents);

    /// <summary>Takes the money held by an authorisation, then books it. The ledger only ever sees captured money.</summary>
    public async Task<Charge> Capture(string authorisationId)
    {
        var charge = await router.Capture(authorisationId);
        if (!charge.Succeeded) return charge;

        await ledgerService.PostEntry(new LedgerServiceRequest
        {
            Reference = $"capture:{charge.Id}",
            OrderId = charge.OrderId,
            DebitAccount = "clearing:card",
            CreditAccount = "receivable:orders",
            AmountCents = charge.AmountCents
        });
        return charge;
    }

    public Task<Refund> Refund(string chargeId) => router.ReverseCharge(chargeId);
}

[Collaborator(
    Direction = Direction.Downstream,
    Protocol = "HTTPS",
    DataDescription = "Charge card",
    Description = "Card payment provider",
    System = "Stripe",
    Relationship = Relationship.External)]
public class StripeClient(HttpClient http)
{
    public async Task<StripeReply> ChargeCard(StripeRequest request)
    {
        var response = await http.PostAsJsonAsync("v1/payment_intents", request);
        if ((int)response.StatusCode >= 500) return new StripeReply { Status = "unavailable" };
        return await response.Content.ReadFromJsonAsync<StripeReply>() ?? new StripeReply { Status = "unavailable" };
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
        var response = await http.PostAsJsonAsync("v2/transactions", request);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<VisaReply>() ?? new VisaReply();
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = ".NET 10",
    Protocol = "gRPC",
    DataDescription = "Post entry",
    Description = "Double-entry ledger",
    Name = "LedgerService",
    System = "Billing",
    Relationship = Relationship.Internal,
    Repository = "shop/ledgerservice",
    Owner = "Billing team")]
public class LedgerServiceClient(GrpcChannel channel)
{
    public Task<LedgerServiceReply> PostEntry(LedgerServiceRequest request) =>
        channel.UnaryAsync<LedgerServiceRequest, LedgerServiceReply>("billing.Ledger/PostEntry", request, TimeSpan.FromSeconds(3));
}
