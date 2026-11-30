namespace Shop.Analytics.ReportingUi;

public sealed record DateRange(DateOnly From, DateOnly To)
{
    public int Days => To.DayNumber - From.DayNumber + 1;
}

public sealed record ReportFilter(DateRange Range, string? Source, string? EventType);

/// <summary>Checks what a user typed in the filter bar before it is turned into SQL.</summary>
public static class DateRangeValidator
{
    // Picking a longer window than this scans most of the table for little benefit; ask for a scheduled export instead.
    public const int MaxSpanDays = 366;

    public static void EnsureValid(DateRange range, DateOnly today)
    {
        if (range.To < range.From) throw new InvalidFilterException("The end date is before the start date");
        if (range.To > today) throw new InvalidFilterException("The end date is in the future");
        if (range.Days > MaxSpanDays) throw new InvalidFilterException($"Choose at most {MaxSpanDays} days");
    }

    public static DateRange LastDays(int days, DateOnly today) => new(today.AddDays(-(days - 1)), today);

    public static DateRange PreviousMonth(DateOnly today)
    {
        var first = new DateOnly(today.Year, today.Month, 1).AddMonths(-1);
        return new DateRange(first, first.AddMonths(1).AddDays(-1));
    }
}

public static class FilterSql
{
    private static readonly HashSet<string> KnownSources = ["ordering", "catalog"];

    public static string Where(ReportFilter filter)
    {
        var clauses = new List<string>
        {
            $"event_date BETWEEN DATE '{filter.Range.From:yyyy-MM-dd}' AND DATE '{filter.Range.To:yyyy-MM-dd}'"
        };
        if (filter.Source is { Length: > 0 } source)
        {
            if (!KnownSources.Contains(source)) throw new InvalidFilterException($"Unknown source {source}");
            clauses.Add($"source = '{source}'");
        }

        if (filter.EventType is { Length: > 0 } type)
            clauses.Add($"event_type = '{type.Replace("'", "''")}'");
        return string.Join(" AND ", clauses);
    }
}
