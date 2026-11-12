namespace Shop.Catalog.SupplierFeed;

public class InboxOptions
{
    public const string Section = "Inbox";

    public string Directory { get; set; } = "/var/supplier-feed/inbox";
    public string QuarantineDirectory { get; set; } = "/var/supplier-feed/quarantine";
}

public class QuarantineOptions
{
    public const string Section = "Quarantine";

    public int KeepDays { get; set; } = 30;
}

public class ScheduleOptions
{
    public const string Section = "Schedule";

    // The supplier promises the file for the early morning; anything after this time is reported as missing.
    public TimeOnly ExpectedBy { get; set; } = new(5, 30);
    public TimeSpan CheckEvery { get; set; } = TimeSpan.FromMinutes(10);
    public DayOfWeek[] SkipDays { get; set; } = { DayOfWeek.Sunday };
}

public class AlertOptions
{
    public const string Section = "Alerts";

    public string Channel { get; set; } = "#catalog-feeds";
    public int ConsecutiveRefusalsBeforePaging { get; set; } = 3;
}

public class SupplierFeedOptions
{
    public InboxOptions Inbox { get; set; } = new();
    public QuarantineOptions Quarantine { get; set; } = new();
    public ScheduleOptions Schedule { get; set; } = new();
    public AlertOptions Alerts { get; set; } = new();
}
