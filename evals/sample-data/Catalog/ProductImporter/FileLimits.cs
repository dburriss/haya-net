namespace Shop.Catalog.ProductImporter;

/// <summary>Size ceilings for an uploaded supplier file; a bigger file is turned away before parsing starts.</summary>
public static class ImportFileLimits
{
    public const int MaxRows = 50_000;
    public const long MaxBytes = 40L * 1024 * 1024;

    public static bool Accepts(int rows, long bytes) => rows <= MaxRows && bytes <= MaxBytes;
}
