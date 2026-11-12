namespace Shop.Catalog.ImageService;

public static class ImageMetrics
{
    public const string Served = "images.served";
    public const string Generated = "images.generated";
    public const string BytesOut = "images.bytes-out";
    public const string Refused = "images.refused";
}

public class ImageCounters
{
    private readonly Dictionary<string, long> _values = new();

    public void Add(string name, long by = 1) => _values[name] = _values.GetValueOrDefault(name) + by;

    public long Get(string name) => _values.GetValueOrDefault(name);

    public double GeneratedShare() => Get(ImageMetrics.Served) == 0 ? 0 : Get(ImageMetrics.Generated) / (double)Get(ImageMetrics.Served);
}
