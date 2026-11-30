namespace Shop.Warehouse.StockLevels;

/// <summary>Settings bound from the "StockLevels" section of appsettings.json.</summary>
public class StockLevelsOptions
{
    public const string SectionName = "StockLevels";

    /// <summary>How many seconds a count may be served from memory by the warm-up job.</summary>
    public int WarmCacheSeconds { get; set; } = 45;

    /// <summary>Largest request accepted by the HTTP layer before it reaches the validator.</summary>
    public int MaxRequestSkus { get; set; } = 250;

    /// <summary>Batch size used when reading from the database.</summary>
    public int ReadBatchSize { get; set; } = 40;

    public FeatureFlags Features { get; set; } = new();

    public DatabaseOptions Database { get; set; } = new();

    public RefreshOptions Refresh { get; set; } = new();
}

public class DatabaseOptions
{
    public string ConnectionName { get; set; } = "stockdb";

    public int CommandTimeoutSeconds { get; set; } = 15;

    public bool UseReadReplica { get; set; }
}

public class RefreshOptions
{
    public int IntervalSeconds { get; set; } = 20;

    public int HotSkuCount { get; set; } = 500;

    public int MaxConsecutiveFailures { get; set; } = 5;
}

/// <summary>Switches that can be flipped per environment without a deploy.</summary>
public class FeatureFlags
{
    public bool WarmHotSkus { get; set; } = true;

    public bool IncludeDiscontinued { get; set; }

    public bool EmitLowStockEvents { get; set; } = true;
}
