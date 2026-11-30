namespace Shop.Billing.FraudCheck;

public class FraudOptions
{
    public const string Section = "Fraud";

    /// <summary>Scores from here upwards are held for a person to look at.</summary>
    public double ReviewFrom { get; set; } = 0.7;
    public double DeclineFrom { get; set; } = 0.95;
    public int ScoreCacheSeconds { get; set; } = 120;
    public int VelocityWindowMinutes { get; set; } = 10;
    public int VelocityMaxOrders { get; set; } = 5;
    public string[] BlockedCountries { get; set; } = [];
}

public class ModelOptions
{
    public const string Section = "FraudModel";

    public string Address { get; set; } = "http://fraudmodel.billing.svc:5002";
    public int BreakerFailures { get; set; } = 5;
    public int BreakerOpenSeconds { get; set; } = 30;
}

public class FraudSettings
{
    public FraudOptions Fraud { get; set; } = new();
    public ModelOptions FraudModel { get; set; } = new();
    public Dictionary<string, bool> Features { get; set; } = new();
}
