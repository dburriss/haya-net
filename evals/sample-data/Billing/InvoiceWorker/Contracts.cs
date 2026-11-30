namespace Shop.Billing.InvoiceWorker;

public class OrderEventsRequest
{
    public string Topic { get; init; } = "ordering.order-events.v1";
    public TimeSpan Wait { get; init; } = TimeSpan.FromSeconds(1);
}

public class LedgerServiceRequest
{
    public string OrderId { get; init; } = "";
}

public record LedgerLineDto(string Reference, string Account, string Side, long AmountCents);

public class LedgerServiceReply
{
    public List<LedgerLineDto> Entries { get; init; } = new();
}

public class EmailGatewayRequest
{
    public string Recipient { get; init; } = "";
    public string Template { get; init; } = "";
    public string Subject { get; init; } = "";
    public string Body { get; init; } = "";
    public string IdempotencyKey { get; init; } = "";
}
