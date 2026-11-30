namespace Shop.Catalog.CatalogApi;

public record CategoryNode(string Slug, string Title, string? ParentSlug);

public record Crumb(string Slug, string Title);

public class CategoryTree(IReadOnlyList<CategoryNode> nodes, BrowseOptions options)
{
    private readonly Dictionary<string, CategoryNode> _bySlug = nodes.ToDictionary(n => n.Slug, StringComparer.OrdinalIgnoreCase);

    public bool Exists(string slug) => _bySlug.ContainsKey(slug);

    public IReadOnlyList<Crumb> Breadcrumbs(string slug)
    {
        var trail = new List<Crumb>();
        var current = _bySlug.GetValueOrDefault(slug);
        while (current is not null && trail.Count < options.BreadcrumbDepth)
        {
            trail.Insert(0, new Crumb(current.Slug, current.Title));
            current = current.ParentSlug is null ? null : _bySlug.GetValueOrDefault(current.ParentSlug);
        }
        return trail;
    }

    public IReadOnlyList<string> Descendants(string slug)
    {
        var found = new List<string>();
        var queue = new Queue<string>();
        queue.Enqueue(slug);
        while (queue.Count > 0)
        {
            var parent = queue.Dequeue();
            foreach (var child in nodes.Where(n => string.Equals(n.ParentSlug, parent, StringComparison.OrdinalIgnoreCase)))
            {
                found.Add(child.Slug);
                queue.Enqueue(child.Slug);
            }
        }
        return found;
    }
}
