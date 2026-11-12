namespace Shop.Storefront.WebShop;

public record PageRequest(int Page, int Size)
{
    public const int DefaultSize = 24;
    public const int MaxSize = 48;
    public const int MaxPage = 50;

    public int From => (Page - 1) * Size;

    public static PageRequest Create(int page, int size) =>
        new(Math.Clamp(page, 1, MaxPage), size <= 0 ? DefaultSize : Math.Min(size, MaxSize));
}

public static class SearchQueryBuilder
{
    public const int MinLength = 2;
    private const int MaxLength = 120;

    // Queries too short to match anything well are answered locally, without calling the search service.
    public static string? Build(string? text)
    {
        var trimmed = (text ?? string.Empty).Trim();
        if (trimmed.Length < MinLength) return null;

        var collapsed = string.Join(' ', trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
        return collapsed.Length > MaxLength ? collapsed[..MaxLength] : collapsed;
    }
}
