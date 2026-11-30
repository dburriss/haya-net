namespace Shop.Catalog.ReviewsApi;

/// <summary>The reviews pilot runs for a fixed period, after which it is evaluated.</summary>
public static class ExperimentWindow
{
    public static readonly DateOnly EndsOn = new(2027, 1, 31);

    public static bool Active(DateOnly today) => today <= EndsOn;
}
