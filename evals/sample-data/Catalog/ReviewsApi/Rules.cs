using System.Text.RegularExpressions;

namespace Shop.Catalog.ReviewsApi;

public record Verdict(bool IsValid, string? Reason)
{
    public static readonly Verdict Ok = new(true, null);
    public static Verdict Fail(string reason) => new(false, reason);
}

public partial class ReviewRules
{
    private const int MinTextLength = 20;
    private const int MaxTextLength = 2000;
    private static readonly TimeSpan EditWindow = TimeSpan.FromDays(14);

    public Verdict Check(Review review)
    {
        if (review.Rating is < 1 or > 5) return Verdict.Fail("A rating is between 1 and 5");

        var length = review.Text.Trim().Length;
        if (length < MinTextLength) return Verdict.Fail($"Tell us a bit more: at least {MinTextLength} characters");
        if (length > MaxTextLength) return Verdict.Fail($"At most {MaxTextLength} characters");
        return Verdict.Ok;
    }

    public static bool StillEditable(Review earlier, DateTimeOffset now) => now - earlier.CreatedAt <= EditWindow;

    // Reviews that carry a link wait for a moderator; everything else is shown straight away.
    public static ReviewStatus Moderate(Review review) =>
        Link().IsMatch(review.Text) ? ReviewStatus.Held : ReviewStatus.Approved;

    [GeneratedRegex(@"https?://|www\.", RegexOptions.IgnoreCase)]
    private static partial Regex Link();
}

public class ReviewsDbRequest
{
    public Review Review { get; init; } = new("", "", "", 0, "", DateTimeOffset.MinValue);
}
