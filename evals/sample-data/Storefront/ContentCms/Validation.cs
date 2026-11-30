using System.Text.RegularExpressions;

namespace Shop.Storefront.ContentCms;

public static class LandingPageSlug
{
    private const int MaxLength = 80;
    private static readonly Regex Allowed = new("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.Compiled);

    // Slugs are lower case words joined by single hyphens; anything else is rejected before it reaches the database.
    public static string? Normalise(string? raw)
    {
        var candidate = (raw ?? string.Empty).Trim().ToLowerInvariant();
        if (candidate.Length is 0 or > MaxLength) return null;
        return Allowed.IsMatch(candidate) ? candidate : null;
    }
}
