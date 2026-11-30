namespace Shop.Catalog.SupplierFeed;

/// <summary>Size ceilings for a feed file taken from the inbox.</summary>
public static class FeedFileLimits
{
    public const int MaxRows = 20_000;
    public const long MaxBytes = 25L * 1024 * 1024;

    public static bool Accepts(int rows, long bytes) => rows <= MaxRows && bytes <= MaxBytes;
}
