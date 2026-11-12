namespace Shop.Billing.PaymentGateway;

public class StripeRequest
{
    public string Operation { get; init; } = "";
    public string Reference { get; init; } = "";
    public string? PaymentIntentId { get; init; }
    public long Amount { get; init; }
    public string Currency { get; init; } = "eur";
    public string IdempotencyKey { get; init; } = "";
}

public class StripeReply
{
    public string Id { get; init; } = "";
    public string Status { get; init; } = "";
    public string? Code { get; init; }
    public string Reference { get; init; } = "";
    public long Amount { get; init; }
}

public class VisaRequest
{
    public string Operation { get; init; } = "";
    public string Reference { get; init; } = "";
    public string? TransactionId { get; init; }
    public string Amount { get; init; } = "0.00";
}

public class VisaReply
{
    public string TransactionId { get; init; } = "";
    public string ResponseCode { get; init; } = "05";
    public string Reference { get; init; } = "";
    public string Amount { get; init; } = "0.00";
}

public class LedgerServiceRequest
{
    public string Reference { get; init; } = "";
    public string OrderId { get; init; } = "";
    public string DebitAccount { get; init; } = "";
    public string CreditAccount { get; init; } = "";
    public long AmountCents { get; init; }
}

public class LedgerServiceReply
{
    public bool Posted { get; init; }
    public bool Duplicate { get; init; }
}
