using System.Net.Http.Json;
using Confluent.Kafka;
using Grpc.Net.Client;
using Haya;

[assembly: App(
    Name = "InvoiceWorker",
    Description = "Produces and sends invoices",
    System = "Billing",
    Repository = "shop/invoiceworker",
    Owner = "Billing team",
    Technology = ".NET 10",
    Kind = AppKind.Worker,
    Lifecycle = "production",
    Tier = "3",
    Tags = new[] { "finance", "batch" })]

namespace Shop.Billing.InvoiceWorker;

[Responsibility(Description = "Creates an invoice for each order")]
[Responsibility(Description = "Emails invoices")]
public class InvoiceWorker(OrderEventsClient orderEvents, LedgerServiceClient ledgerService, InvoiceMailer mailer)
{
    public async Task<bool> RunOnce()
    {
        var polled = await orderEvents.ConsumeOrders(new OrderEventsRequest());
        if (polled is null) return false;

        var placed = OrderPlacedParser.Parse(polled.Message.Value);
        if (placed is null)
        {
            orderEvents.Commit(polled);
            return false;
        }

        var sent = await OnOrderPlaced(placed);
        // Not committed while the invoice is still waiting, so the event comes round again.
        if (sent) orderEvents.Commit(polled);
        return sent;
    }

    public async Task<bool> OnOrderPlaced(OrderPlaced orderPlaced)
    {
        var booked = await ledgerService.ReadEntries(new LedgerServiceRequest { OrderId = orderPlaced.OrderId });
        if (PaymentTotals.CapturedCents(booked.Entries) < orderPlaced.TotalCents) return false;

        var invoice = InvoiceBuilder.Build(orderPlaced, DateTimeOffset.UtcNow);
        await mailer.Send(invoice);
        return true;
    }
}

[Collaborator(
    Interaction = Interaction.Consumes,
    Technology = "Kafka",
    Protocol = "Kafka",
    DataDescription = "Consume orders",
    Description = "Stream of order lifecycle events",
    Name = "OrderEvents",
    System = "Ordering",
    Relationship = Relationship.Internal,
    Repository = "shop/orderevents",
    Owner = "Ordering team")]
public class OrderEventsClient(IConsumer<string, string> consumer)
{
    private bool _subscribed;

    public Task<ConsumeResult<string, string>?> ConsumeOrders(OrderEventsRequest request)
    {
        if (!_subscribed)
        {
            consumer.Subscribe(request.Topic);
            _subscribed = true;
        }
        return Task.FromResult(consumer.Consume(request.Wait));
    }

    public void Commit(ConsumeResult<string, string> result) => consumer.Commit(result);
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = ".NET 10",
    Protocol = "gRPC",
    DataDescription = "Read entries",
    Description = "Double-entry ledger",
    Name = "LedgerService",
    System = "Billing",
    Relationship = Relationship.Internal,
    Repository = "shop/ledgerservice",
    Owner = "Billing team")]
public class LedgerServiceClient(GrpcChannel channel)
{
    public Task<LedgerServiceReply> ReadEntries(LedgerServiceRequest request) =>
        channel.UnaryAsync<LedgerServiceRequest, LedgerServiceReply>("billing.Ledger/EntriesFor", request, TimeSpan.FromSeconds(3));
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "Node.js",
    Protocol = "HTTPS",
    DataDescription = "Send invoice",
    Description = "Sends email to customers",
    Name = "EmailGateway",
    System = "Notifications",
    Relationship = Relationship.Internal,
    Repository = "shop/emailgateway",
    Owner = "Notifications team")]
public class EmailGatewayClient(HttpClient http)
{
    public async Task SendInvoice(EmailGatewayRequest request)
    {
        using var message = new HttpRequestMessage(HttpMethod.Post, "emails") { Content = JsonContent.Create(request) };
        // The gateway drops a second message with the same key, so a replayed event cannot mail the customer twice.
        message.Headers.Add("Idempotency-Key", request.IdempotencyKey);
        var response = await http.SendAsync(message);
        response.EnsureSuccessStatusCode();
    }
}
