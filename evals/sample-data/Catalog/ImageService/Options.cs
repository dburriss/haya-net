namespace Shop.Catalog.ImageService;

public class ImageLimitsOptions
{
    public const string Section = "Limits";

    public int MaxOriginalMegabytes { get; set; } = 12;
    public int MaxPixelsWide { get; set; } = 8_000;
    public int MaxRequestedWidth { get; set; } = 4_000;
}

public class VariantCacheOptions
{
    public const string Section = "VariantCache";

    public int MaxEntries { get; set; } = 500;
    public TimeSpan Ttl { get; set; } = TimeSpan.FromMinutes(10);
}

public class HttpDeliveryOptions
{
    public const string Section = "Delivery";

    public int MaxAgeDays { get; set; } = 30;
    public bool Immutable { get; set; } = true;
    public string CdnHost { get; set; } = "https://img.shop.example";
}

public class PlaceholderOptions
{
    public const string Section = "Placeholder";

    // The blurred preview shown while the real picture loads. Small enough to be inlined into the page.
    public int Width { get; set; } = 16;
    public int Quality { get; set; } = 30;
}

public class ImageServiceOptions
{
    public ImageLimitsOptions Limits { get; set; } = new();
    public VariantCacheOptions VariantCache { get; set; } = new();
    public HttpDeliveryOptions Delivery { get; set; } = new();
    public PlaceholderOptions Placeholder { get; set; } = new();
}
