namespace Shop.Storefront.MobileBff;

/// <summary>What the mobile apps are allowed to ask for.</summary>
public static class PageRequestRules
{
    public const int MaxPageSize = 60;

    public static string? Check(int size) =>
        size is < 1 or > MaxPageSize ? $"size must be between 1 and {MaxPageSize}" : null;
}

/// <summary>The catalog is asked for smaller pages than the app may request, to keep responses light on mobile data.</summary>
public static class UpstreamPaging
{
    public const int MaxPerCall = 40;

    public static int Clamp(int size) => Math.Min(size, MaxPerCall);
}

public class ProductPager
{
    public int SizeToFetch(int requested) =>
        PageRequestRules.Check(requested) is { } problem
            ? throw new ArgumentOutOfRangeException(nameof(requested), problem)
            : UpstreamPaging.Clamp(requested);
}
