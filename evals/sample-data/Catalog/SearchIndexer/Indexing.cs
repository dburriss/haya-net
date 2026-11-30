using System.Text.Json;
using Elastic.Clients.Elasticsearch;

namespace Shop.Catalog.SearchIndexer;

public record ProductChanged(string Sku, string Type, string Name, string Brand, string Category, string Description);

public static class ChangeTypes
{
    public const string Updated = "Updated";
    public const string Discontinued = "Discontinued";
}

public record IndexDocument(string Sku, string Name, string Category, string Text)
{
    // Long descriptions drown the name and brand in the ranking, so only the start of one is searchable.
    private const int BodyBudget = 200;

    public static IndexDocument From(ProductChanged change)
    {
        var body = change.Description.Length > BodyBudget ? change.Description[..BodyBudget] : change.Description;
        return new IndexDocument(change.Sku, change.Name, change.Category, $"{change.Name} {change.Brand} {change.Category} {body}");
    }
}

public static class ChangeReader
{
    // A message with no value is a tombstone: the key is the sku that was removed from the catalog.
    public static ProductChanged Read(string key, string? value)
    {
        if (string.IsNullOrEmpty(value))
            return new ProductChanged(key, ChangeTypes.Discontinued, "", "", "", "");

        return JsonSerializer.Deserialize<ProductChanged>(value)
               ?? throw new JsonException("Empty product change");
    }

    public static bool IsRemoval(ProductChanged change) => change.Type == ChangeTypes.Discontinued;
}

public class IndexWriter(ElasticsearchClient client)
{
    private const string Index = "products-v3";

    public Task Put(IndexDocument document) => client.IndexAsync(Index, document.Sku, document);

    public Task Remove(string sku) => client.DeleteAsync(Index, sku);
}

public class CatalogEventsRequest
{
    public string Topic { get; init; } = "catalog.product-changes.v1";
    public TimeSpan Wait { get; init; } = TimeSpan.FromSeconds(1);
}
