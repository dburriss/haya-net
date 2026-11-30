namespace Shop.Catalog.CatalogDb;

public record Migration(int Version, string Name, string Script);

/// <summary>Schema changes in the order they were applied. Each script is meant for mongosh and is safe to run twice.</summary>
public static class Migrations
{
    public static IReadOnlyList<Migration> All { get; } = new[]
    {
        new Migration(1, "create-products", "db.createCollection('products')"),
        new Migration(2, "unique-sku", "db.products.createIndex({ sku: 1 }, { unique: true, name: 'ux_products_sku' })"),
        new Migration(3, "category-name-index", "db.products.createIndex({ category: 1, name: 1 }, { name: 'ix_products_category_name' })"),
        new Migration(4, "add-brand", "db.products.updateMany({ brand: { $exists: false } }, { $set: { brand: '' } })"),
        new Migration(5, "discontinued-ttl", "db.products.createIndex({ discontinuedAt: 1 }, { expireAfterSeconds: 2592000, name: 'ttl_products_discontinued' })"),
        new Migration(6, "price-in-cents", "db.products.find({ price: { $type: 'double' } }).forEach(p => db.products.updateOne({ _id: p._id }, { $set: { priceCents: Math.round(p.price * 100) }, $unset: { price: '' } }))"),
        new Migration(7, "drop-legacy-colour", "db.products.updateMany({}, { $unset: { colour: '' } })")
    };

    public static int Latest => All[^1].Version;

    public static IReadOnlyList<Migration> Pending(int applied) => All.Where(m => m.Version > applied).ToList();
}
