namespace Shop.Warehouse.PickingApp;

/// <summary>Turns raw scanner input into scans, with the separator and checksum rules of the floor devices.</summary>
public class ScanDecoder(ScannerOptions options)
{
    public PickScan Decode(string raw, string pickerId)
    {
        var kind = BarcodeFormats.Classify(raw);
        if (kind != BarcodeKind.Product) throw new BadBarcodeException(raw);

        var parts = raw.Split(options.Separator, StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || !int.TryParse(parts[1], out var quantity) || quantity <= 0)
            throw new BadBarcodeException(raw);

        return new PickScan(BarcodeFormats.StripChecksum(parts[0]), quantity, pickerId);
    }

    public bool IsDuplicate(string raw, string previous, TimeSpan sincePrevious) =>
        raw == previous && sincePrevious < TimeSpan.FromMilliseconds(options.DebounceMs);
}

public static class ShortReasons
{
    public static readonly IReadOnlyList<string> Known = ["not found", "damaged", "wrong item", "bin empty"];

    public static string Normalise(string? reason) =>
        Known.FirstOrDefault(k => string.Equals(k, reason?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? "other";
}
