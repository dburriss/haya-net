namespace Shop.Catalog.SearchApi;

public record Suggestion(string Text, string Kind);

public class SuggestionBook(SuggestOptions options)
{
    private readonly SortedSet<string> _terms = new(StringComparer.OrdinalIgnoreCase);
    private readonly SortedSet<string> _categories = new(StringComparer.OrdinalIgnoreCase);

    public void Learn(string term) => _terms.Add(term.Trim());

    public void LearnCategory(string category) => _categories.Add(category.Trim());

    public IReadOnlyList<Suggestion> For(string prefix)
    {
        var typed = prefix.Trim();
        if (typed.Length < options.MinPrefix) return Array.Empty<Suggestion>();

        var found = _terms
            .Where(t => t.StartsWith(typed, StringComparison.OrdinalIgnoreCase))
            .Select(t => new Suggestion(t, "term"));

        if (options.IncludeCategories)
            found = found.Concat(_categories.Where(c => c.StartsWith(typed, StringComparison.OrdinalIgnoreCase)).Select(c => new Suggestion(c, "category")));

        return found.Take(options.MaxSuggestions).ToList();
    }
}
