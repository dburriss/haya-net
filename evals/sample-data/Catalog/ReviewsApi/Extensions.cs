namespace Shop.Catalog.ReviewsApi;

public static class ReviewExtensions
{
    public static bool IsVisible(this Review review) => review.Status == ReviewStatus.Approved;

    public static IEnumerable<Review> Visible(this IEnumerable<Review> reviews) => reviews.Where(r => r.IsVisible());

    public static IReadOnlyDictionary<int, int> Histogram(this IEnumerable<Review> reviews) =>
        Enumerable.Range(1, 5).ToDictionary(stars => stars, stars => reviews.Count(r => r.Rating == stars));

    public static string Stars(this int rating) => new string('★', rating) + new string('☆', 5 - rating);
}
