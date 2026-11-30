namespace Shop.Catalog.SupplierFeed;

/// <summary>The feed is being replaced; after this date the inbox no longer accepts files.</summary>
public static class SunsetPlan
{
    public static readonly DateOnly SwitchOffOn = new(2027, 3, 31);

    public static bool Closed(DateOnly today) => today >= SwitchOffOn;
}
