namespace Shop.Storefront.ContentCms;

public enum PageState { Draft, InReview, Published, Archived }

public record PageDraft(string Slug, string Locale, string Title, string Body, PageState State, string Author, DateTimeOffset UpdatedAt);

public record PageRevision(long Id, string Slug, string Locale, int Number, string Title, string Body, string Author, DateTimeOffset CreatedAt);

/// <summary>Allowed moves between page states. Published pages are never edited in place: an edit starts a new draft.</summary>
public class PublishingWorkflow(ContentCmsOptions options)
{
    private static readonly Dictionary<PageState, PageState[]> Transitions = new()
    {
        [PageState.Draft] = new[] { PageState.InReview, PageState.Published, PageState.Archived },
        [PageState.InReview] = new[] { PageState.Draft, PageState.Published },
        [PageState.Published] = new[] { PageState.Archived },
        [PageState.Archived] = new[] { PageState.Draft }
    };

    public bool CanMove(PageState from, PageState to)
    {
        if (!Transitions[from].Contains(to)) return false;
        // With approvals switched on a draft has to pass through review first.
        return !(options.Publishing.RequireApproval && from == PageState.Draft && to == PageState.Published);
    }

    public PageDraft Move(PageDraft draft, PageState to, DateTimeOffset now)
    {
        if (!CanMove(draft.State, to)) throw new InvalidStateChangeException(draft.State, to);
        return draft with { State = to, UpdatedAt = now };
    }
}

public class RevisionNumbering
{
    public int Next(IEnumerable<PageRevision> existing) => existing.Select(r => r.Number).DefaultIfEmpty(0).Max() + 1;

    public IReadOnlyList<PageRevision> Latest(IEnumerable<PageRevision> existing, int keep) =>
        existing.OrderByDescending(r => r.Number).Take(keep).ToList();
}
