namespace Shop.Catalog.SearchApi;

public record IndexerHealth(bool Answered, TimeSpan Took);

public class IndexerProbe(IndexerOptions options)
{
    public bool WithinBudget(IndexerHealth health) => health.Answered && health.Took < options.Timeout / 2;

    public string Describe(IndexerHealth health) =>
        health.Answered ? $"index answered in {health.Took.TotalMilliseconds:0} ms" : "index did not answer";
}
