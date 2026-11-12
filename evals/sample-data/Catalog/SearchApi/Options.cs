namespace Shop.Catalog.SearchApi;

public class ResultCacheOptions
{
    public const string Section = "ResultCache";

    public bool Enabled { get; set; } = true;
    public TimeSpan Ttl { get; set; } = TimeSpan.FromSeconds(45);
    public int MaxQueries { get; set; } = 2_000;
}

public class SuggestOptions
{
    public const string Section = "Suggest";

    public int MinPrefix { get; set; } = 2;
    public int MaxSuggestions { get; set; } = 8;
    public bool IncludeCategories { get; set; } = true;
}

public class IndexerOptions
{
    public const string Section = "SearchIndexer";

    public string BaseAddress { get; set; } = "https://searchindexer.catalog.internal";
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(2);
}

public class RankingOptions
{
    public double NameBoost { get; set; } = 3.0;
    public double BrandBoost { get; set; } = 2.0;
    public double CategoryBoost { get; set; } = 1.0;
    public double MinimumScore { get; set; } = 0.15;
}

public class SearchApiOptions
{
    public ResultCacheOptions ResultCache { get; set; } = new();
    public SuggestOptions Suggest { get; set; } = new();
    public IndexerOptions Indexer { get; set; } = new();
    public RankingOptions Ranking { get; set; } = new();
}
