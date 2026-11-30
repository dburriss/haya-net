namespace Shop.Catalog.ImageService;

public interface IImageEvent
{
    string ImageId { get; }
    DateTimeOffset At { get; }
}

public record VariantServed(string ImageId, int Width, bool FromCache, DateTimeOffset At) : IImageEvent;

public record VariantGenerated(string ImageId, int Width, int Bytes, DateTimeOffset At) : IImageEvent;

public record OriginalRefused(string ImageId, string Reason, DateTimeOffset At) : IImageEvent;
