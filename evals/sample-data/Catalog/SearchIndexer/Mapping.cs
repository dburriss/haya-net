namespace Shop.Catalog.SearchIndexer;

/// <summary>The suggestion entry written next to each product so the search box can complete names.</summary>
public record SuggestEntry(string Sku, string Input, int Weight);

public record IndexedProductSummary(string Sku, string Name);

public record IndexedProductSnapshot(string Sku, string Name, string Category, string Text, DateTimeOffset IndexedAt);

public static class DocumentMapper
{
    public static SuggestEntry ToSuggest(IndexDocument document) =>
        new(document.Sku, document.Name, document.Category == "Clearance" ? 1 : 10);

    public static IndexedProductSummary ToSummary(IndexDocument document) => new(document.Sku, document.Name);

    public static IndexedProductSnapshot ToSnapshot(IndexDocument document, TimeProvider clock) =>
        new(document.Sku, document.Name, document.Category, document.Text, clock.GetUtcNow());

    public static ProductChanged ToChange(IndexedProductSnapshot snapshot) =>
        new(snapshot.Sku, ChangeTypes.Updated, snapshot.Name, "", snapshot.Category, snapshot.Text);
}
