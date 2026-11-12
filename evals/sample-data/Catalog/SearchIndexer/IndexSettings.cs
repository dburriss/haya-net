namespace Shop.Catalog.SearchIndexer;

/// <summary>Settings and mapping used when a new version of the products index is created.</summary>
public static class IndexSettings
{
    public const string Mapping = """
        {
          "settings": { "number_of_shards": 3, "number_of_replicas": 1 },
          "mappings": {
            "properties": {
              "sku":      { "type": "keyword" },
              "name":     { "type": "text", "analyzer": "dutch" },
              "category": { "type": "keyword" },
              "text":     { "type": "text", "analyzer": "dutch" },
              "brand":    { "type": "text", "analyzer": "standard" }
            }
          }
        }
        """;

    public static string IndexName(ReindexOptions options) => $"{options.IndexPrefix}{options.Version}";

    public static string NextIndexName(ReindexOptions options) => $"{options.IndexPrefix}{options.Version + 1}";
}
