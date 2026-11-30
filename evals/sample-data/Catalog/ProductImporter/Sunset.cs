namespace Shop.Catalog.ProductImporter;

/// <summary>The importer is being replaced; scheduled imports stop on this date.</summary>
public static class SunsetPlan
{
    public static readonly DateOnly SwitchOffOn = new(2027, 6, 30);

    public static bool Closed(DateOnly today) => today >= SwitchOffOn;
}
