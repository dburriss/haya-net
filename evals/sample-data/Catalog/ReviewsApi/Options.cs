namespace Shop.Catalog.ReviewsApi;

public class RateLimitOptions
{
    public const string Section = "RateLimit";

    public bool Enabled { get; set; } = true;
    public int PerDay { get; set; } = 5;
    public int PerHour { get; set; } = 2;
}

public class DisplayOptions
{
    public const string Section = "Display";

    // The product page shows the start of a long review with a "read more" link.
    public int SnippetLength { get; set; } = 300;
    public int PinAfterHelpfulVotes { get; set; } = 10;
    public string DateFormat { get; set; } = "d MMM yyyy";
}

public class VotingOptions
{
    public const string Section = "Voting";

    public bool Enabled { get; set; } = true;
    public bool AllowOwnReview { get; set; }
}

public class ReviewsCacheOptions
{
    public const string Section = "Cache";

    public TimeSpan SummaryTtl { get; set; } = TimeSpan.FromMinutes(2);
    public int MaxProducts { get; set; } = 10_000;
}

public class ReviewsApiOptions
{
    public RateLimitOptions RateLimit { get; set; } = new();
    public DisplayOptions Display { get; set; } = new();
    public VotingOptions Voting { get; set; } = new();
    public ReviewsCacheOptions Cache { get; set; } = new();
}
