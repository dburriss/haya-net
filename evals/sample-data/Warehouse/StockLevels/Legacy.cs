namespace Shop.Warehouse.StockLevels;

/// <summary>Reads the 2019 location-coded SKUs that some older catalog items still carry.</summary>
[Obsolete("Location-coded SKUs were retired with the old WMS; use StockItemMapper with canonical SKUs.")]
public static class LegacySkuDecoder
{
    public static (string Sku, string Aisle) Split(string coded)
    {
        var at = coded.IndexOf('@');
        return at < 0 ? (coded, "") : (coded[..at], coded[(at + 1)..]);
    }
}

public static class LegacyCounts
{
    /// <summary>The old nightly export wrote counts as text with a trailing unit marker such as "12u".</summary>
    public static int ParseExport(string text)
    {
        var digits = new string(text.Where(char.IsDigit).ToArray());
        return digits.Length == 0 ? 0 : int.Parse(digits);
    }
}
