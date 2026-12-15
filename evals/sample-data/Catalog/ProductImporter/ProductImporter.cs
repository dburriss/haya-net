using Haya;
using MongoDB.Driver;
using Renci.SshNet;

[assembly: App(
    Name = "ProductImporter",
    Description = "Loads products from supplier feeds",
    System = "Catalog",
    Repository = "shop/productimporter",
    Owner = "Catalog team",
    Technology = ".NET 10",
    Kind = AppKind.Worker,
    Lifecycle = "deprecated",
    Tier = "3",
    Tags = new[] { "legacy", "batch", "suppliers" })]

namespace Shop.Catalog.ProductImporter;

[Responsibility(Description = "Imports supplier product data", Tags = new[] { "legacy" })]
public class ProductImporter(CatalogDbClient catalogDb, SupplierFeedClient supplierFeed)
{
    public async Task<ImportReport> Import(string feedId)
    {
        var csv = await supplierFeed.ReadFeed(new SupplierFeedRequest { FeedId = feedId });
        var batch = FeedParser.Parse(csv);

        if (!batch.WithinTolerance)
            return new ImportReport(feedId, Applied: 0, Rejected: batch.Rejected, Held: 0, Aborted: true);

        var known = await catalogDb.ListPrices(batch.Rows.Select(r => r.Sku));
        var applied = new List<ProductDoc>();
        var held = 0;
        foreach (var row in batch.Rows)
        {
            if (known.TryGetValue(row.Sku, out var current) && !PriceCheck.Plausible(current, row.PriceCents))
            {
                held++;
                continue;
            }
            applied.Add(ProductDoc.From(row));
        }

        await catalogDb.UpsertProducts(new CatalogDbRequest { Products = applied });
        return new ImportReport(feedId, applied.Count, batch.Rejected, held, Aborted: false);
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "MongoDB",
    Protocol = "MongoDB",
    DataDescription = "Upsert products",
    Description = "Store for products",
    Name = "CatalogDb",
    System = "Catalog",
    Relationship = Relationship.Internal,
    Repository = "shop/catalogdb",
    Owner = "Catalog team")]
public class CatalogDbClient(IMongoDatabase db)
{
    public async Task UpsertProducts(CatalogDbRequest request)
    {
        var collection = db.GetCollection<ProductDoc>("products");
        foreach (var product in request.Products)
            await collection.ReplaceOneAsync(new Dictionary<string, object?> { ["sku"] = product.Sku }, product, upsert: true);
    }

    public async Task<IReadOnlyDictionary<string, long>> ListPrices(IEnumerable<string> skus)
    {
        var collection = db.GetCollection<ProductDoc>("products");
        var prices = new Dictionary<string, long>();
        foreach (var sku in skus)
        {
            var found = await collection.FindOneAsync(new Dictionary<string, object?> { ["sku"] = sku });
            if (found is not null) prices[sku] = found.PriceCents;
        }
        return prices;
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "Node.js",
    Protocol = "SFTP",
    DataDescription = "Read feed",
    Description = "Receives the nightly supplier file",
    Name = "SupplierFeed",
    System = "Catalog",
    Relationship = Relationship.Internal,
    Repository = "shop/supplierfeed",
    Owner = "Catalog team")]
public class SupplierFeedClient(SftpClient sftp)
{
    public Task<string> ReadFeed(SupplierFeedRequest request) =>
        sftp.ReadAllTextAsync($"/outbound/{request.FeedId}.csv");
}
