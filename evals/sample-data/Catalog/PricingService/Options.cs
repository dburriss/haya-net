namespace Shop.Catalog.PricingService;

public class RuleSourceOptions
{
    public const string Section = "RuleSource";

    public string BaseAddress { get; set; } = "https://pricingrules.catalog.internal";
    public int Attempts { get; set; } = 3;
    public TimeSpan FirstBackoff { get; set; } = TimeSpan.FromMilliseconds(200);

    // How long the last good rules may be used when the rules service cannot be reached at all.
    public TimeSpan StaleGrace { get; set; } = TimeSpan.FromMinutes(15);
}

public class GrpcHostOptions
{
    public const string Section = "GrpcHost";

    public int Port { get; set; } = 5001;
    public int RequestTimeoutMs { get; set; } = 1500;
    public int MaxMessageKb { get; set; } = 256;
}

public class CurrencyOptions
{
    public const string Section = "Currencies";

    public string Home { get; set; } = "EUR";
    public Dictionary<string, decimal> Rates { get; set; } = new()
    {
        ["EUR"] = 1m,
        ["GBP"] = 0.86m,
        ["SEK"] = 11.2m
    };
}

public class PricingFlags
{
    public bool StackPromotions { get; set; } = true;
    public bool ExplainPrices { get; set; }
}

public class PricingServiceOptions
{
    public RuleSourceOptions RuleSource { get; set; } = new();
    public GrpcHostOptions GrpcHost { get; set; } = new();
    public CurrencyOptions Currencies { get; set; } = new();
    public PricingFlags Flags { get; set; } = new();
}
