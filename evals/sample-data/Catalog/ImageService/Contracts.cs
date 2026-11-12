namespace Shop.Catalog.ImageService;

public class ImageStoreRequest
{
    public string Key { get; init; } = "";
    public byte[] Content { get; init; } = Array.Empty<byte>();
    public string ContentType { get; init; } = "image/webp";
}
