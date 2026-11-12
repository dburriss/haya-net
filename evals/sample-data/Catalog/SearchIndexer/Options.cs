namespace Shop.Catalog.SearchIndexer;

public class BulkOptions
{
    public const string Section = "Bulk";

    public int BatchSize { get; set; } = 500;
    public TimeSpan MaxWait { get; set; } = TimeSpan.FromSeconds(5);
}

public class DeadLetterOptions
{
    public const string Section = "DeadLetter";

    public string Topic { get; set; } = "catalog.product-changes.dlq";
    public int MaxDeliveries { get; set; } = 5;
}

public class ReindexOptions
{
    public const string Section = "Reindex";

    public string Alias { get; set; } = "products";
    public string IndexPrefix { get; set; } = "products-v";
    public int Version { get; set; } = 3;
    public int Parallelism { get; set; } = 4;
}

public class ConsumerOptions
{
    public const string Section = "Consumer";

    public string GroupId { get; set; } = "search-indexer";
    public bool AutoCommit { get; set; }
    public TimeSpan PollTimeout { get; set; } = TimeSpan.FromSeconds(1);
}

public class SearchIndexerOptions
{
    public BulkOptions Bulk { get; set; } = new();
    public DeadLetterOptions DeadLetter { get; set; } = new();
    public ReindexOptions Reindex { get; set; } = new();
    public ConsumerOptions Consumer { get; set; } = new();
}
