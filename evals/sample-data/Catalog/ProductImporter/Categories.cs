namespace Shop.Catalog.ProductImporter;

/// <summary>Suppliers have their own category names. This table translates them to the shop's categories.</summary>
public class CategoryMap
{
    public const string Fallback = "uncategorised";

    private static readonly Dictionary<string, string> Table = new(StringComparer.OrdinalIgnoreCase)
    {
        ["TV & AUDIO"] = "tv-audio",
        ["Televisions"] = "tv-audio",
        ["Whitegoods"] = "large-appliances",
        ["Small appliances"] = "small-appliances",
        ["Phones"] = "phones",
        ["Mobile"] = "phones",
        ["Computing"] = "computers"
    };

    public string Translate(string supplierCategory) =>
        Table.GetValueOrDefault(supplierCategory.Trim(), Fallback);

    public bool IsKnown(string supplierCategory) => Table.ContainsKey(supplierCategory.Trim());
}
