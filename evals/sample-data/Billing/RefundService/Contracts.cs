namespace Shop.Billing.RefundService;

/// <summary>Body of POST /refunds, as sent by the returns flow.</summary>
public class RefundRequest
{
    public string OrderId { get; init; } = "";
    public long AmountCents { get; init; }
    public string Reason { get; init; } = "";
}

public class PaymentGatewayRequest
{
    public string ChargeId { get; init; } = "";
    public long AmountCents { get; init; }
    public string Reason { get; init; } = "";
}

public class PaymentGatewayReply
{
    public bool Refunded { get; init; }
    public string? RefundId { get; init; }
    public string? DeclineCode { get; init; }
}

public class LedgerServiceRequest
{
    public string Reference { get; init; } = "";
    public string OrderId { get; init; } = "";
    public string DebitAccount { get; init; } = "";
    public string CreditAccount { get; init; } = "";
    public long AmountCents { get; init; }

    public LedgerEntry ToEntry() => LedgerEntry.Simple(Reference, OrderId, DebitAccount, CreditAccount, AmountCents);
}

public class LedgerServiceReply
{
    public bool Posted { get; init; }
    public bool Duplicate { get; init; }
}
