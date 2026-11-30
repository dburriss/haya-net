namespace Shop.Billing.PaymentGateway;

public class StripeOptions
{
    public const string Section = "Stripe";

    public string BaseUrl { get; set; } = "https://api.stripe.example/";
    public string ApiVersion { get; set; } = "2024-06-20";
    public int TimeoutSeconds { get; set; } = 8;
    public string WebhookSecret { get; set; } = "";
    public int WebhookToleranceSeconds { get; set; } = 300;
}

public class VisaDirectOptions
{
    public const string Section = "VisaDirect";

    public string BaseUrl { get; set; } = "https://sandbox.visa.example/";
    public int TimeoutSeconds { get; set; } = 6;
    public string AcquirerId { get; set; } = "";
}

public class CardOptions
{
    public const string Section = "Cards";

    /// <summary>How many times a capture that failed with a soft decline is tried again.</summary>
    public int CaptureRetries { get; set; } = 2;
    public int RetryBaseDelayMs { get; set; } = 200;
    public int NetworkHoldDays { get; set; } = 7;
    public int ReconciliationHourUtc { get; set; } = 3;
}

public class FeeOptions
{
    public const string Section = "Fees";

    public int PercentBasisPoints { get; set; } = 140;
    public long FixedCents { get; set; } = 25;
    public int InternationalSurchargeBasisPoints { get; set; } = 100;
}

public class GatewaySettings
{
    public StripeOptions Stripe { get; set; } = new();
    public VisaDirectOptions VisaDirect { get; set; } = new();
    public CardOptions Cards { get; set; } = new();
    public FeeOptions Fees { get; set; } = new();
    public Dictionary<string, bool> Features { get; set; } = new();
}
