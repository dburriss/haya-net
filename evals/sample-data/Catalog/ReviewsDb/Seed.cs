namespace Shop.Catalog.ReviewsDb;

public static class SeedReviews
{
    public static IReadOnlyList<ReviewDocument> All { get; } = new[]
    {
        new ReviewDocument("r1", "TV-OLED-55", "c-100", 5, "Great picture and easy to set up, would buy again without hesitation.", DateTimeOffset.Parse("2025-03-01T10:00:00Z"), "Approved"),
        new ReviewDocument("r2", "TV-OLED-55", "c-101", 3, "The screen is lovely but the speakers are weak, so plan on a soundbar.", DateTimeOffset.Parse("2025-03-04T08:30:00Z"), "Approved"),
        new ReviewDocument("r3", "PH-MOB-128", "c-102", 4, "Battery lasts two days. Details at www.example.com/review", DateTimeOffset.Parse("2025-03-05T17:45:00Z"), "Held")
    };
}
