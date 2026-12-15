using System.Net.Http.Json;
using System.Text;
using Haya;

[assembly: App(
    Name = "ReturnsApi",
    Description = "Handles customer returns",
    System = "Ordering",
    Repository = "shop/returnsapi",
    Owner = "Ordering team",
    Technology = ".NET 8",
    Kind = AppKind.Api,
    Lifecycle = "experimental",
    Tier = "3",
    Tags = new[] { "returns", "customer-facing" })]

namespace Shop.Ordering.ReturnsApi;

[Responsibility(Description = "Accepts return requests")]
[Responsibility(Description = "Triggers refunds")]
public class ReturnsApi(OrderServiceClient orderService, RefundServiceClient refundService, LegacyErpClient legacyErp)
{
    private readonly ReturnPolicy _policy = new();

    public async Task<ReturnRequest> RequestReturn(string orderId, string reason)
    {
        var parsed = Enum.TryParse<ReturnReason>(reason, ignoreCase: true, out var r) ? r : ReturnReason.Other;
        var order = await orderService.LookUpOrder(new OrderServiceRequest { OrderId = orderId });
        var id = $"ret-{orderId}";

        if (order.Status != "Delivered")
            return new ReturnRequest(id, orderId, parsed, ReturnState.Rejected, "Only delivered orders can be returned");
        if (!_policy.WithinWindow(order, DateTimeOffset.UtcNow))
            return new ReturnRequest(id, orderId, parsed, ReturnState.Rejected, $"The {_policy.WindowDays} day return window has passed");

        var amount = _policy.RefundCents(order, parsed);
        var refund = await refundService.Refund(new RefundServiceRequest { OrderId = orderId, AmountCents = amount, Reason = parsed.ToString() });
        var state = refund.Accepted ? ReturnState.Refunded : ReturnState.Accepted;

        try
        {
            await legacyErp.SyncReturns(new LegacyErpRequest { ReturnId = id, OrderId = orderId, AmountCents = amount });
        }
        catch (HttpRequestException)
        {
            // Finance reconciles from the refund service; the ERP being down must not undo a customer's refund.
        }
        return new ReturnRequest(id, orderId, parsed, state, null);
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = ".NET 10",
    Protocol = "HTTPS",
    DataDescription = "Look up order",
    Description = "Owns the lifecycle of an order",
    Name = "OrderService",
    System = "Ordering",
    Relationship = Relationship.Internal,
    Repository = "shop/orderservice",
    Owner = "Ordering team")]
public class OrderServiceClient(HttpClient http)
{
    public async Task<OrderSnapshot> LookUpOrder(OrderServiceRequest request) =>
        await http.GetFromJsonAsync<OrderSnapshot>($"orders/{request.OrderId}/snapshot")
        ?? throw new KeyNotFoundException(request.OrderId);
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = ".NET 10",
    Protocol = "HTTPS",
    DataDescription = "Refund",
    Description = "Coordinates refunds",
    Name = "RefundService",
    System = "Billing",
    Relationship = Relationship.Internal,
    Repository = "shop/refundservice",
    Owner = "Billing team",
    Responsibilities = new[] { "Refunds a charge and reverses its ledger entries" })]
public class RefundServiceClient(HttpClient http)
{
    public async Task<RefundServiceReply> Refund(RefundServiceRequest request)
    {
        var response = await http.PostAsJsonAsync("refunds", request);
        return new RefundServiceReply { Accepted = response.IsSuccessStatusCode };
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "SAP",
    Protocol = "SOAP",
    DataDescription = "Sync returns",
    Description = "The old ERP, owned by finance",
    Name = "LegacyErp",
    System = "Ordering",
    Relationship = Relationship.Internal)]
public class LegacyErpClient(HttpClient http)
{
    public async Task SyncReturns(LegacyErpRequest request)
    {
        using var content = new StringContent(SoapEnvelope.ReturnSync(request), Encoding.UTF8, "text/xml");
        var response = await http.PostAsync("erp/returns", content);
        response.EnsureSuccessStatusCode();
    }
}
