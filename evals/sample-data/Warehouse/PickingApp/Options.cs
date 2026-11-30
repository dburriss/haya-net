namespace Shop.Warehouse.PickingApp;

/// <summary>Settings bound from the "Picking" section of appsettings.json.</summary>
public class PickingOptions
{
    public const string SectionName = "Picking";

    public SessionOptions Sessions { get; set; } = new();

    public RouteOptions Route { get; set; } = new();

    public ScannerOptions Scanner { get; set; } = new();

    public PickingFlags Flags { get; set; } = new();
}

public class SessionOptions
{
    public int IdleTimeoutMinutes { get; set; } = 20;

    public int MaxOpenPerPicker { get; set; } = 3;

    public int SweepEverySeconds { get; set; } = 45;
}

public class RouteOptions
{
    public int AislesPerZone { get; set; } = 6;

    public bool Snake { get; set; } = true;
}

public class ScannerOptions
{
    public string Separator { get; set; } = "*";

    public int BeepOnErrorMs { get; set; } = 400;

    public int DebounceMs { get; set; } = 150;
}

public class PickingFlags
{
    public bool ShowStockOnPickList { get; set; } = true;

    public bool RequireToteScan { get; set; }

    public bool PrintLabelAfterPick { get; set; } = true;
}
