using System.Diagnostics.Metrics;

namespace Shop.Storefront.ContentCms;

public record CheckResult(string Name, bool Ok, string? Message = null);

public class MigrationVersionCheck(Func<Task<int>> appliedVersion)
{
    public async Task<CheckResult> Run()
    {
        var applied = await appliedVersion();
        return applied >= ContentDbVersion.Required
            ? new CheckResult("schema", true)
            : new CheckResult("schema", false, $"Database is at version {applied}, this build needs {ContentDbVersion.Required}");
    }
}

public static class ContentDbVersion
{
    public const int Required = 6;
}

public static class CmsMetrics
{
    private static readonly Meter Meter = new("Shop.Storefront.ContentCms", "1.0");

    public static readonly Counter<long> BannersServed = Meter.CreateCounter<long>("contentcms.banners.served");
    public static readonly Counter<long> CacheHits = Meter.CreateCounter<long>("contentcms.cache.hits");
    public static readonly Counter<long> CacheMisses = Meter.CreateCounter<long>("contentcms.cache.misses");
    public static readonly Counter<long> UploadsRejected = Meter.CreateCounter<long>("contentcms.uploads.rejected");
}
