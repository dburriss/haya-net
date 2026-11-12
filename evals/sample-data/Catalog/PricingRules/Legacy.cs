namespace Shop.Catalog.PricingRules;

/// <summary>Rules used to be written as one line per sku in a text file: "SKU kind value". A few suppliers still send it.</summary>
public static class LegacyRuleText
{
    [Obsolete("Upload the CSV format through BatchLoader instead.")]
    public static Rule? Parse(string line, DateTimeOffset from, DateTimeOffset until)
    {
        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 3 || !long.TryParse(parts[2], out var value)) return null;
        return new Rule(parts[0], parts[1] == "promo" ? RuleKind.Promotion : RuleKind.Base, value, from, until);
    }
}
