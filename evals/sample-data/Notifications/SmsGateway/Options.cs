namespace Shop.Notifications.SmsGateway;

/// <summary>Settings bound from the "Sms" section of appsettings.json.</summary>
public class SmsOptions
{
    public const string SectionName = "Sms";

    public SenderOptions Senders { get; set; } = new();

    public DeferralOptions Deferral { get; set; } = new();

    public LedgerOptions Ledger { get; set; } = new();

    public SmsFlags Flags { get; set; } = new();

    // Shown to operators on the status page. The enforced window is QuietHours in Domain.cs.
    public string QuietHoursStart { get; set; } = "22:00";

    public string QuietHoursEnd { get; set; } = "07:30";

    public int PromotionalPerDay { get; set; } = 3;
}

public class SenderOptions
{
    public string Transactional { get; set; } = "SHOP";

    public string Promotional { get; set; } = "SHOPDEALS";

    public string FallbackNumber { get; set; } = "+31200000000";
}

public class DeferralOptions
{
    public int ExpireAfterHours { get; set; } = 6;

    public int FlushEverySeconds { get; set; } = 120;

    public int FlushBatchSize { get; set; } = 200;
}

public class LedgerOptions
{
    public string Directory { get; set; } = "./ledger";

    public int KeepDays { get; set; } = 14;
}

public class SmsFlags
{
    public bool AppendOptOutText { get; set; } = true;

    public bool RejectUnicode { get; set; }

    public bool DryRun { get; set; }
}
