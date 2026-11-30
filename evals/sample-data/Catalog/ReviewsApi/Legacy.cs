namespace Shop.Catalog.ReviewsApi;

/// <summary>Reviews imported from the old shop carried a 0 to 10 score. It was halved and rounded when they were migrated.</summary>
public static class TenPointScores
{
    [Obsolete("Only used by the migration replay; new reviews are 1 to 5 stars.")]
    public static int ToStars(int tenPoint) => Math.Clamp((int)Math.Ceiling(tenPoint / 2.0), 1, 5);
}
