namespace Shop.Billing.LedgerDb;

/// <summary>Housekeeping settings kept next to the schema so DBAs and developers read the same numbers.</summary>
public static class Maintenance
{
    /// <summary>Tax law asks for ten years. Rows older than this may be exported and dropped.</summary>
    public const int RetentionYears = 10;

    public const int PartitionsAhead = 3;

    public static readonly TimeSpan BackupEvery = TimeSpan.FromHours(6);

    public static string PartitionName(int year, int month) => $"ledger_entries_{year}{month:00}";

    public static string CreatePartition(int year, int month)
    {
        var from = new DateOnly(year, month, 1);
        var to = from.AddMonths(1);
        return $"create table if not exists {PartitionName(year, month)} partition of ledger_entries for values from ('{from:yyyy-MM-dd}') to ('{to:yyyy-MM-dd}');";
    }

    public static IEnumerable<string> UpcomingPartitions(DateOnly today) =>
        Enumerable.Range(0, PartitionsAhead + 1).Select(i => today.AddMonths(i)).Select(d => CreatePartition(d.Year, d.Month));

    public static DateOnly RetentionCutoff(DateOnly today) => today.AddYears(-RetentionYears);
}
