namespace Shop.Billing.FraudCheck;

/// <summary>Reads the blocked country list from the ops spreadsheet export once an hour.</summary>
public class BlocklistRefreshJob(FraudOptions options)
{
    public DateTimeOffset? LastRefresh { get; private set; }

    public int Apply(string csvLine, DateTimeOffset now)
    {
        options.BlockedCountries = csvLine.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(c => c.ToUpperInvariant())
            .Distinct()
            .ToArray();
        LastRefresh = now;
        return options.BlockedCountries.Length;
    }

    public bool Due(DateTimeOffset now) => LastRefresh is null || now - LastRefresh > TimeSpan.FromHours(1);
}

public class ReviewQueueReport(DecisionStore store)
{
    public async Task<int> Count() => (await store.AwaitingReview()).Count;
}
