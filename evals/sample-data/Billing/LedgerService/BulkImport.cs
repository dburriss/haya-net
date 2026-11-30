namespace Shop.Billing.LedgerService;

/// <summary>Limit of the file-upload import that finance used before the intake job existed.</summary>
[Obsolete("The upload import was replaced by the intake job.")]
public static class BulkPosting
{
    public const int MaxEntries = 200;

    public static bool Fits(int entries) => entries <= MaxEntries;
}
