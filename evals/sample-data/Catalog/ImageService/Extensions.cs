namespace Shop.Catalog.ImageService;

public static class ImageExtensions
{
    public static bool IsThumbnail(this int width) => width <= 240;

    public static string Kilobytes(this int bytes) => $"{bytes / 1024.0:0.#} KB";

    public static ImageSpec WithFormat(this ImageSpec spec, ImageFormat format) => spec with { Format = format };

    public static IEnumerable<int> Ladder(this IEnumerable<int> requested) =>
        requested.Select(WidthLadder.Snap).Distinct().OrderBy(w => w);
}
