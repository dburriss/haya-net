namespace Shop.Analytics.ReportingUi;

// "A dashboard" is shown in three shapes: the entry in the menu, the card on the home page and the printable view.

public sealed record DashboardSummary(string Id, string Title, int TileCount);

public sealed record DashboardSnapshot(string Id, DateTimeOffset RenderedAt, int ReadyTiles, int DelayedTiles);

public sealed record DashboardCard(string Id, string Headline, string Freshness);

public static class DashboardMapper
{
    public static DashboardSummary ToSummary(DashboardDefinition definition) =>
        new(definition.Id, definition.Title, definition.Tiles.Count);

    public static DashboardSnapshot ToSnapshot(string id, DashboardView view) => new(
        id,
        view.RenderedAt,
        view.Tiles.Count(t => t.Status == "Ready"),
        view.Tiles.Count(t => t.Status != "Ready"));

    public static DashboardCard ToCard(string id, DashboardView view, DateTimeOffset now)
    {
        var age = now - view.RenderedAt;
        var freshness = age.TotalMinutes < 1 ? "just now" : $"{(int)age.TotalMinutes} min ago";
        return new DashboardCard(id, view.Title, freshness);
    }

    public static IReadOnlyList<DashboardSummary> Menu(IEnumerable<DashboardDefinition> all, ReportingUser user, DashboardAccessPolicy policy) =>
        all.Where(d => policy.CanOpen(user, d.Id)).Select(ToSummary).OrderBy(s => s.Title).ToList();
}

public abstract record ReportingEvent(DateTimeOffset At);

public sealed record DashboardRendered(DateTimeOffset At, string Id, bool FromCache) : ReportingEvent(At);

public sealed record DigestSent(DateTimeOffset At, string Recipient, string Id) : ReportingEvent(At);

public sealed record ExportDownloaded(DateTimeOffset At, string User, int Rows) : ReportingEvent(At);
