namespace Shop.Storefront.ContentDb;

/// <summary>How many earlier versions of a published page the store keeps for rollback.</summary>
public static class RevisionRetention
{
    public const int KeepRevisions = 25;

    public static int ToTrim(int stored) => Math.Max(0, stored - KeepRevisions);
}

/// <summary>Unpublished drafts are dropped after a while.</summary>
public static class DraftRetention
{
    public const int KeepDays = 60;

    public static DateTimeOffset CutoffFor(DateTimeOffset now) => now.AddDays(-KeepDays);
}
