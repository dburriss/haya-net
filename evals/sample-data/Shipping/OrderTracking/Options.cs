namespace Shop.Shipping.OrderTracking;

/// <summary>Settings bound from the "Tracking" section of appsettings.json.</summary>
public class TrackingOptions
{
    public const string SectionName = "Tracking";

    public int DelayNoticeAfterHours { get; set; } = 12;

    public int HistoryLimit { get; set; } = 40;

    public AccessOptions Access { get; set; } = new();

    public BackfillOptions Backfill { get; set; } = new();

    public TrackingFlags Flags { get; set; } = new();
}

public class AccessOptions
{
    public int MaxWrongGuesses { get; set; } = 5;

    public int LockoutMinutes { get; set; } = 30;

    public int PostalCodeChars { get; set; } = 4;
}

public class BackfillOptions
{
    public int BatchSize { get; set; } = 100;

    public int PauseSeconds { get; set; } = 5;

    public bool Enabled { get; set; }
}

public class TrackingFlags
{
    public bool ShowLastScanText { get; set; } = true;

    public bool SendDelayNotices { get; set; }

    public bool AllowTrackingNumberLookup { get; set; } = true;
}
