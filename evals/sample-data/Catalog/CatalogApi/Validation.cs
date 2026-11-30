using System.Text.RegularExpressions;

namespace Shop.Catalog.CatalogApi;

public static partial class SlugRules
{
    private const int LongestSlug = 64;

    public static bool IsValid(string? slug, bool strict)
    {
        if (string.IsNullOrWhiteSpace(slug) || slug.Length > LongestSlug) return false;
        return strict ? Strict().IsMatch(slug) : Relaxed().IsMatch(slug);
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex Strict();

    [GeneratedRegex("^[a-zA-Z0-9_-]+$")]
    private static partial Regex Relaxed();
}

public class ListingRequestValidator(CatalogFlags flags)
{
    public void EnsureValid(string category, int page, int? pageSize)
    {
        if (!SlugRules.IsValid(category, flags.IsOn(FlagNames.StrictSlugs)))
            throw new BadListingRequestException($"'{category}' is not a category name");
        if (page < 1) throw new BadListingRequestException("Pages start at 1");
        if (pageSize is < 0) throw new BadListingRequestException("A page size cannot be negative");
    }
}

public static class ProductIdRules
{
    public static bool Looks(string id) => id.Length == 24 && id.All(Uri.IsHexDigit);
}
