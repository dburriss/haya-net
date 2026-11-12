namespace Shop.Catalog.ProductImporter;

public record ProductDraft(string Sku, string Name, string CategorySlug, long PriceCents, string Currency);

public record ProductDocSummary(string Sku, string Name);

public record ImportSnapshot(string FeedId, int Rows, int Applied, DateTimeOffset TakenAt);

public class DraftMapper(CategoryMap categories, NameCleaner names)
{
    public ProductDraft ToDraft(FeedRow row) =>
        new(row.Sku, names.Clean(row.Name), categories.Translate(row.Category), row.PriceCents, row.Currency.ToUpperInvariant());

    public ProductDoc ToDoc(ProductDraft draft) =>
        new(draft.Sku, draft.Name, draft.CategorySlug, draft.PriceCents, draft.Currency);

    public ProductDocSummary ToSummary(ProductDoc doc) => new(doc.Sku, doc.Name);

    public ImportSnapshot ToSnapshot(ImportReport report, int rows, TimeProvider clock) =>
        new(report.FeedId, rows, report.Applied, clock.GetUtcNow());
}
