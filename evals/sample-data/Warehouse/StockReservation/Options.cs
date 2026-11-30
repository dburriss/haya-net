namespace Shop.Warehouse.StockReservation;

/// <summary>Settings bound from the "Reservations" section of appsettings.json.</summary>
public class ReservationOptions
{
    public const string SectionName = "Reservations";

    public int DefaultHoldMinutes { get; set; } = 15;

    public int MaxLinesPerOrder { get; set; } = 40;

    public int MaxUnitsPerLine { get; set; } = 99;

    public SweeperOptions Sweeper { get; set; } = new();

    public ReservationFlags Flags { get; set; } = new();
}

public class SweeperOptions
{
    public int IntervalSeconds { get; set; } = 60;

    public int GraceSeconds { get; set; } = 120;

    public int BatchLimit { get; set; } = 500;
}

public class ReservationFlags
{
    public bool AllowPartialHolds { get; set; }

    public bool PublishExpiryEvents { get; set; } = true;

    public bool DryRunSweeper { get; set; }
}
