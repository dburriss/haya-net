namespace Shop.Catalog.ImageService;

public record ImageSpec(string ImageId, int Width, ImageFormat Format);

public record ImageResponse(byte[] Bytes, string ContentType, string CacheControl, string ETag);

public record ImageSummary(string ImageId, int Width);

public record ImageSnapshot(string ImageId, int Width, int Bytes, DateTimeOffset At);

public class ImageResponseMapper(HttpDeliveryOptions delivery)
{
    public ImageResponse ToResponse(ImageSpec spec, byte[] bytes) =>
        new(bytes, FormatNegotiation.ContentType(spec.Format), CacheControl(), ETagFor(spec));

    public ImageSummary ToSummary(ImageSpec spec) => new(spec.ImageId, spec.Width);

    public ImageSnapshot ToSnapshot(ImageSpec spec, byte[] bytes, TimeProvider clock) =>
        new(spec.ImageId, spec.Width, bytes.Length, clock.GetUtcNow());

    public string Url(ImageSpec spec) =>
        $"{delivery.CdnHost}/i/{spec.ImageId}?w={spec.Width}&f={FormatNegotiation.Extension(spec.Format)}";

    private string CacheControl() =>
        $"public, max-age={TimeSpan.FromDays(delivery.MaxAgeDays).TotalSeconds:0}{(delivery.Immutable ? ", immutable" : "")}";

    private static string ETagFor(ImageSpec spec) => $"\"{spec.ImageId}-{spec.Width}-{spec.Format}\"";
}
