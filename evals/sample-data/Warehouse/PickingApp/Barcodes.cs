namespace Shop.Warehouse.PickingApp;

public enum BarcodeKind
{
    Product,
    Tote,
    Location
}

public static class BarcodeFormats
{
    // Tote and cage labels are printed with a 99 prefix so they can never collide with a product code.
    private const string TotePrefix = "99";
    private const string LocationPrefix = "LOC";

    public static BarcodeKind Classify(string raw)
    {
        var code = raw.Trim();
        if (code.StartsWith(LocationPrefix, StringComparison.OrdinalIgnoreCase)) return BarcodeKind.Location;
        return code.StartsWith(TotePrefix, StringComparison.Ordinal) ? BarcodeKind.Tote : BarcodeKind.Product;
    }

    public static bool IsToteLabel(string raw) => Classify(raw) == BarcodeKind.Tote;

    public static string StripChecksum(string code) =>
        code.Length > 1 && char.IsDigit(code[^1]) && code.All(char.IsDigit) ? code[..^1] : code;
}
