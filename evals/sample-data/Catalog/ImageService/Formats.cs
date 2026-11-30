namespace Shop.Catalog.ImageService;

public enum ImageFormat
{
    Avif,
    Webp,
    Jpeg
}

public static class FormatNegotiation
{
    /// <summary>Picks the best format the browser says it understands. A client that names nothing we know gets JPEG.</summary>
    public static ImageFormat Choose(string? acceptHeader)
    {
        if (string.IsNullOrWhiteSpace(acceptHeader)) return ImageFormat.Jpeg;
        if (acceptHeader.Contains("image/avif", StringComparison.OrdinalIgnoreCase)) return ImageFormat.Avif;
        if (acceptHeader.Contains("image/webp", StringComparison.OrdinalIgnoreCase)) return ImageFormat.Webp;
        return ImageFormat.Jpeg;
    }

    public static string ContentType(ImageFormat format) => format switch
    {
        ImageFormat.Avif => "image/avif",
        ImageFormat.Webp => "image/webp",
        _ => "image/jpeg"
    };

    public static string Extension(ImageFormat format) => format switch
    {
        ImageFormat.Avif => "avif",
        ImageFormat.Webp => "webp",
        _ => "jpg"
    };
}
