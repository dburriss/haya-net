namespace Shop.Billing.RefundService;

public class RefundOptions
{
    public const string Section = "Refunds";

    /// <summary>Days after the charge during which a refund is still accepted.</summary>
    public int WindowDays { get; set; } = 45;
    public int ApprovalExpiryDays { get; set; } = 7;
    public int StuckAfterMinutes { get; set; } = 30;
    public bool NotifyCustomer { get; set; } = true;
}

public class PaymentGatewayOptions
{
    public const string Section = "PaymentGateway";

    public string BaseUrl { get; set; } = "http://paymentgateway.billing.svc/";
    public int TimeoutSeconds { get; set; } = 10;
}

public class LedgerOptions
{
    public const string Section = "Ledger";

    public string Address { get; set; } = "http://ledgerservice.billing.svc:5001";
    public int DeadlineSeconds { get; set; } = 3;
}

public class RefundSettings
{
    public RefundOptions Refunds { get; set; } = new();
    public PaymentGatewayOptions PaymentGateway { get; set; } = new();
    public LedgerOptions Ledger { get; set; } = new();
    public Dictionary<string, bool> Features { get; set; } = new();
}
