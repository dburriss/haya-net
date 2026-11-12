namespace Shop.Catalog.ReviewsDb;

public record DatabaseSettings(string ReplicaSet, int Members, string WriteConcern, int ConnectionPoolMax);

public static class Deployment
{
    // Experimental service: a single small replica set is enough, and nothing here is worth a majority write wait.
    public static DatabaseSettings Production { get; } = new("rs-reviews", 3, "1", 50);

    public static DatabaseSettings Development { get; } = new("rs-reviews-dev", 1, "1", 10);
}

public record RetentionPolicy(string Collection, TimeSpan? KeepFor);

public static class Retention
{
    public static IReadOnlyList<RetentionPolicy> All { get; } = new[]
    {
        new RetentionPolicy("reviews", null),
        new RetentionPolicy("review_audit", TimeSpan.FromDays(180))
    };
}
