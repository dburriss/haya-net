namespace Shop.Shipping.ShipmentApi;

/// <summary>Settings bound from the "Shipments" section of appsettings.json.</summary>
public class ShipmentOptions
{
    public const string SectionName = "Shipments";

    public OrderEventOptions OrderEvents { get; set; } = new();

    public MonitoringOptions Monitoring { get; set; } = new();

    public DispatchOptions Dispatch { get; set; } = new();

    public ShipmentFlags Flags { get; set; } = new();
}

public class OrderEventOptions
{
    public string Topic { get; set; } = "ordering.order-events.v1";

    public string GroupId { get; set; } = "shipment-api";

    public int PollMilliseconds { get; set; } = 500;

    public int MaxPerMinute { get; set; } = 600;
}

public class MonitoringOptions
{
    public int BookedAlertHours { get; set; } = 24;

    public int ScanEveryMinutes { get; set; } = 10;

    public int MaxAlertsPerScan { get; set; } = 50;
}

public class DispatchOptions
{
    public string TimeZone { get; set; } = "Europe/Amsterdam";

    public int CutOffHour { get; set; } = 17;

    public bool SkipPublicHolidays { get; set; }
}

public class ShipmentFlags
{
    public bool RequireCustomsForNonEu { get; set; } = true;

    public bool AutoRetryExceptions { get; set; }

    public bool PublishStatusEvents { get; set; } = true;
}
