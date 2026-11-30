namespace Shop.Billing.LedgerService;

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
    public string? Problem { get; init; }
}

public class LedgerDbRequest
{
    public LedgerEntry? Entry { get; init; }
    public string? OrderId { get; init; }
}
