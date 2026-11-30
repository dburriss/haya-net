namespace Shop.Catalog.ImageService;

public class ImageRequestRules(ImageLimitsOptions limits)
{
    private const int LongestId = 64;

    public string? Problem(string imageId, int width)
    {
        if (string.IsNullOrWhiteSpace(imageId) || imageId.Length > LongestId) return "Not an image id";
        if (imageId.Contains("..") || imageId.Contains('/')) return "Image ids are plain names";
        if (width <= 0) return "A width is required";
        if (width > limits.MaxRequestedWidth) return $"Widths above {limits.MaxRequestedWidth} are not served";
        return null;
    }

    public bool OriginalAcceptable(byte[] original) =>
        original.Length <= limits.MaxOriginalMegabytes * 1024L * 1024L;
}
