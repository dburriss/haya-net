namespace Shop.Billing.PaymentsApi;

/// <summary>Bound from the `Payments` section of appsettings.json.</summary>
public class PaymentsOptions
{
    public const string Section = "Payments";

    public string MerchantDescriptor { get; set; } = "SHOP* ORDER";
    public int AttemptRetentionDays { get; set; } = 90;
    public int AbandonAfterMinutes { get; set; } = 15;
    public bool StoreAttempts { get; set; } = true;
    public string[] AllowedCurrencies { get; set; } = ["EUR"];
}

public class RateLimitOptions
{
    public const string Section = "RateLimit";

    public int Burst { get; set; } = 30;
    public double RefillPerSecond { get; set; } = 3;
}

public class VisaOptions
{
    public const string Section = "Visa";

    public string BaseUrl { get; set; } = "https://sandbox.visa.example/";
    public int TimeoutSeconds { get; set; } = 10;
    public int MaxRetries { get; set; } = 0;
}

public class GatewayOptions
{
    public const string Section = "PaymentGateway";

    public string BaseUrl { get; set; } = "http://paymentgateway.billing.svc/";
    public int TimeoutSeconds { get; set; } = 5;
}

/// <summary>Flat view of the configuration the host hands to the API.</summary>
public class PaymentsSettings
{
    public PaymentsOptions Payments { get; set; } = new();
    public RateLimitOptions RateLimit { get; set; } = new();
    public VisaOptions Visa { get; set; } = new();
    public GatewayOptions PaymentGateway { get; set; } = new();
    public Dictionary<string, bool> Features { get; set; } = new();
}
