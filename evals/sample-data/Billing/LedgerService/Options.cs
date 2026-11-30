namespace Shop.Billing.LedgerService;

public class LedgerOptions
{
    public const string Section = "Ledger";

    /// <summary>Days after month end during which entries can still be posted into that month.</summary>
    public int PeriodGraceDays { get; set; } = 5;
    public int MaxLinesPerEntry { get; set; } = 50;
    public int RecentReferenceCapacity { get; set; } = 10_000;
    public bool PublishPostedEvents { get; set; } = true;
}

public class ArchiveOptions
{
    public const string Section = "Archive";

    public int HotMonths { get; set; } = 24;
    public int BatchSize { get; set; } = 5_000;
    public string Bucket { get; set; } = "shop-ledger-archive";
}

public class LedgerSettings
{
    public LedgerOptions Ledger { get; set; } = new();
    public ArchiveOptions Archive { get; set; } = new();
    public Dictionary<string, bool> Features { get; set; } = new();
}
