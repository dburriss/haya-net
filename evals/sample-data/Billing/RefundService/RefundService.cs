using System.Net.Http.Json;
using Grpc.Net.Client;
using Haya;

[assembly: App(
    Name = "RefundService",
    Description = "Coordinates refunds",
    System = "Billing",
    Repository = "shop/refundservice",
    Owner = "Billing team",
    Technology = ".NET 10",
    Kind = AppKind.Service,
    Lifecycle = "production",
    Tier = "2",
    Tags = new[] { "payments", "returns" })]

namespace Shop.Billing.RefundService;

[Responsibility(Description = "Refunds a charge and reverses its ledger entries")]
[User("Support Agent",
    Kind = AppKind.Agent,
    Technology = "LLM",
    Protocol = "HTTPS",
    DataDescription = "Issues refunds",
    Description = "LLM agent that handles refund requests from customers",
    Relationship = Relationship.Internal,
    Responsibilities = new[] { "Refunds a charge and reverses its ledger entries" })]
public class RefundService(PaymentGatewayClient paymentGateway, LedgerServiceClient ledgerService)
{
    private readonly RefundPolicy _policy = new();

    /// <summary>Entry point for POST /refunds, as called by the returns flow.</summary>
    public Task<RefundReceipt> Refund(RefundRequest request) =>
        Refund(ChargeIds.ForOrder(request.OrderId), request.OrderId, request.Reason, request.AmountCents);

    public async Task<RefundReceipt> Refund(string chargeId, string orderId, string reason, long amountInCents)
    {
        var verdict = _policy.Judge(reason, amountInCents);
        if (verdict == RefundVerdict.Rejected) return RefundReceipt.Rejected(chargeId, "unknown_reason");
        if (verdict == RefundVerdict.NeedsApproval) return RefundReceipt.WaitingForApproval(chargeId);

        var reply = await paymentGateway.RefundCharge(new PaymentGatewayRequest
        {
            ChargeId = chargeId, AmountCents = amountInCents, Reason = reason
        });
        if (!reply.Refunded) return RefundReceipt.Rejected(chargeId, reply.DeclineCode ?? "declined");

        // The ledger is touched only once the provider has paid the money back.
        await ledgerService.PostReversal(new LedgerServiceRequest
        {
            Reference = $"refund:{reply.RefundId}",
            OrderId = orderId,
            DebitAccount = "revenue:sales",
            CreditAccount = "clearing:card",
            AmountCents = amountInCents
        });
        return RefundReceipt.Done(chargeId, reply.RefundId!);
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = ".NET 10",
    Protocol = "HTTPS",
    DataDescription = "Refund charge",
    Description = "Talks to card networks and providers",
    Name = "PaymentGateway",
    System = "Billing",
    Relationship = Relationship.Internal,
    Repository = "shop/paymentgateway",
    Owner = "Billing team")]
public class PaymentGatewayClient(HttpClient http)
{
    public async Task<PaymentGatewayReply> RefundCharge(PaymentGatewayRequest request)
    {
        var response = await http.PostAsJsonAsync($"charges/{request.ChargeId}/refunds", request);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<PaymentGatewayReply>() ?? new PaymentGatewayReply();
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = ".NET 10",
    Protocol = "gRPC",
    DataDescription = "Post reversal",
    Description = "Double-entry ledger",
    Name = "LedgerService",
    System = "Billing",
    Relationship = Relationship.Internal,
    Repository = "shop/ledgerservice",
    Owner = "Billing team",
    Responsibilities = new[] { "Posts ledger entries" })]
public class LedgerServiceClient(GrpcChannel channel)
{
    public Task<LedgerServiceReply> PostReversal(LedgerServiceRequest request) =>
        channel.UnaryAsync<LedgerServiceRequest, LedgerServiceReply>("billing.Ledger/PostEntry", request, TimeSpan.FromSeconds(3));
}
