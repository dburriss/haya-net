namespace Shop.Catalog.ImageService;

public static class WidthLadder
{
    private static readonly int[] Steps = { 120, 240, 480, 960, 1600 };

    public static int Snap(int requested) => Steps.FirstOrDefault(s => s >= requested, Steps[^1]);
}

public static class QualityBands
{
    public const int Thumbnail = 60;
    public const int Full = 82;

    public static int For(int width) => width <= 240 ? Thumbnail : Full;
}

public static class VariantKey
{
    public static string For(string imageId, int width) => $"variants/{imageId}/{width}.webp";
}
