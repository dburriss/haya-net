namespace Shop.Catalog.PricingRules;

public class RuleStoreOptions
{
    public const string Section = "RuleStore";

    public string ConnectionName { get; set; } = "rules-db";
    public int CommandTimeoutSeconds { get; set; } = 10;
}

public class RuleLimitsOptions
{
    public const string Section = "Limits";

    // A single upload from the merchandising tool. Larger files are split by the tool, not by us.
    public int MaxRulesPerBatch { get; set; } = 500;

    public TimeSpan LongestPromotion { get; set; } = TimeSpan.FromDays(31);
}

public class SweeperOptions
{
    public const string Section = "Sweeper";

    public TimeSpan Interval { get; set; } = TimeSpan.FromHours(1);
    public TimeSpan ExpiredRetention { get; set; } = TimeSpan.FromDays(45);
    public int Retries { get; set; } = 4;
}

public class PricingRulesOptions
{
    public RuleStoreOptions Store { get; set; } = new();
    public RuleLimitsOptions Limits { get; set; } = new();
    public SweeperOptions Sweeper { get; set; } = new();
}
