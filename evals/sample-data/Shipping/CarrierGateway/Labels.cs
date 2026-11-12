namespace Shop.Shipping.CarrierGateway;

public record StoredLabel(string TrackingNumber, string Url, DateTimeOffset BookedAt);

/// <summary>Keeps label links for reprints. Carrier links stop working after 7 days, so they are dropped earlier.</summary>
public class LabelCache(TimeProvider clock)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(6);

    private readonly Dictionary<string, StoredLabel> _labels = new();

    public void Add(BookingReply reply) =>
        _labels[reply.TrackingNumber] = new StoredLabel(reply.TrackingNumber, reply.LabelUrl, clock.GetUtcNow());

    public string Find(string trackingNumber)
    {
        if (!_labels.TryGetValue(trackingNumber, out var label))
            throw new KeyNotFoundException($"No label for {trackingNumber}");
        if (clock.GetUtcNow() - label.BookedAt >= Lifetime)
            throw new LabelExpiredException(trackingNumber);
        return label.Url;
    }

    public int Evict()
    {
        var cutoff = clock.GetUtcNow() - Lifetime;
        var stale = _labels.Where(l => l.Value.BookedAt < cutoff).Select(l => l.Key).ToList();
        foreach (var key in stale) _labels.Remove(key);
        return stale.Count;
    }
}

public static class LabelFormats
{
    public static string ContentType(string format) => format.ToUpperInvariant() switch
    {
        "PDF" => "application/pdf",
        "ZPL" => "application/x-zpl",
        "PNG" => "image/png",
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unsupported label format")
    };
}
