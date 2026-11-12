namespace Shop.Catalog.ImageService;

public class ImageException(string message, int status) : Exception(message)
{
    public int Status { get; } = status;
}

public class ImageMissingException(string imageId) : ImageException($"No image {imageId}", 404);

public class ImageRejectedException(string reason) : ImageException(reason, 400);

public class OriginalTooLargeException(long bytes, int limitMb) : ImageException($"{bytes} bytes is over the {limitMb} MB limit", 413);
