using Amazon.S3;
using Haya;
using ImageMagick;

[assembly: App(
    Name = "ImageService",
    Description = "Resizes and serves product images",
    System = "Catalog",
    Repository = "shop/imageservice",
    Owner = "Catalog team",
    Technology = ".NET 10",
    Kind = AppKind.Service,
    Lifecycle = "production",
    Tier = "3",
    Tags = new[] { "media" })]

namespace Shop.Catalog.ImageService;

[Responsibility(Description = "Serves product images in the requested size")]
public class ImageService(ImageStoreClient imageStore)
{
    public async Task<byte[]> Resize(string imageId, int width)
    {
        var step = WidthLadder.Snap(width);
        var key = VariantKey.For(imageId, step);

        var cached = await imageStore.LoadVariant(key);
        if (cached is not null) return cached;

        var original = await imageStore.LoadOriginal(imageId)
                       ?? throw new FileNotFoundException($"No image {imageId}");

        var image = new MagickImage(original);

        // A small original is served as it is. Stretching it to the step would only make it blurry and heavier.
        var effective = Math.Min(step, image.Width);
        image.Resize(effective, 0);
        image.Quality = QualityBands.For(effective);

        var bytes = image.ToByteArray();
        await imageStore.StoreImages(new ImageStoreRequest { Key = key, Content = bytes });
        return bytes;
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "S3",
    Protocol = "S3",
    DataDescription = "Store images",
    Description = "Store for product images",
    Name = "ImageStore",
    System = "Catalog",
    Relationship = Relationship.Internal,
    Repository = "shop/imagestore",
    Owner = "Catalog team")]
public class ImageStoreClient(IAmazonS3 s3)
{
    private const string Bucket = "shop-product-images";

    public async Task<byte[]?> LoadOriginal(string imageId) => await Read($"originals/{imageId}");

    public async Task<byte[]?> LoadVariant(string key) => await Read(key);

    public Task StoreImages(ImageStoreRequest request) =>
        s3.PutObjectAsync(Bucket, request.Key, new MemoryStream(request.Content), request.ContentType);

    private async Task<byte[]?> Read(string key)
    {
        try
        {
            await using var stream = await s3.GetObjectAsync(Bucket, key);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer);
            return buffer.ToArray();
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }
}
