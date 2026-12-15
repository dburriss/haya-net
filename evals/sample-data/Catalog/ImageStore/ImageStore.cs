using Haya;

[assembly: App(
    Name = "ImageStore",
    Description = "Store for product images",
    System = "Catalog",
    Repository = "shop/imagestore",
    Owner = "Catalog team",
    Technology = "S3",
    Kind = AppKind.Database,
    Lifecycle = "production",
    Tier = "3",
    Tags = new[] { "media", "storage" })]

namespace Shop.Catalog.ImageStore;

/// <summary>Layout of the product image bucket: where originals and generated variants live and how long they stay.</summary>
[Responsibility(Description = "Stores original images")]
public class ImageStore
{
    public const string Bucket = "shop-product-images";

    public static IReadOnlyList<LifecycleRule> Lifecycle { get; } = new[]
    {
        new LifecycleRule(Prefixes.Originals, ExpireAfterDays: null, KeepNoncurrentVersionsDays: 365),
        // Variants can always be regenerated from the original, so they are not kept for long.
        new LifecycleRule(Prefixes.Variants, ExpireAfterDays: 90, KeepNoncurrentVersionsDays: null)
    };

    public static string OriginalKey(string imageId) => $"{Prefixes.Originals}{imageId}";
}
