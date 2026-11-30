using System.Text.Json;

namespace Shop.Catalog.SearchIndexer;

/// <summary>Messages written by the old catalog exporter used PascalCase property names and a numeric change type.</summary>
public static class OldMessageShape
{
    [Obsolete("The exporter was switched off; only replays of the 2022 archive still contain this shape.")]
    public static ProductChanged? TryRead(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (!root.TryGetProperty("SKU", out var sku)) return null;

        var type = root.TryGetProperty("ChangeType", out var t) && t.GetInt32() == 2 ? ChangeTypes.Discontinued : ChangeTypes.Updated;
        return new ProductChanged(sku.GetString() ?? "", type, root.GetProperty("Title").GetString() ?? "", "", "", "");
    }
}
