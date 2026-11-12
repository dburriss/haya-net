namespace Shop.Catalog.ImageStore;

public static class Prefixes
{
    public const string Originals = "originals/";
    public const string Variants = "variants/";
}

public record LifecycleRule(string Prefix, int? ExpireAfterDays, int? KeepNoncurrentVersionsDays);
