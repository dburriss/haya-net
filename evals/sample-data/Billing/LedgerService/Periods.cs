namespace Shop.Billing.LedgerService;

/// <summary>Accounting periods are calendar months. A month stays open a few days past its end for late postings.</summary>
public class PeriodCalendar(LedgerOptions options)
{
    public static DateTimeOffset StartOf(DateTimeOffset moment) => new(moment.Year, moment.Month, 1, 0, 0, 0, TimeSpan.Zero);

    public DateTimeOffset ClosesAt(DateTimeOffset periodMoment) =>
        StartOf(periodMoment).AddMonths(1).AddDays(options.PeriodGraceDays);

    public bool IsClosed(DateTimeOffset periodMoment, DateTimeOffset now) => now >= ClosesAt(periodMoment);

    public string Label(DateTimeOffset moment) => $"{moment.Year}-{moment.Month:00}";

    public IEnumerable<string> OpenPeriods(DateTimeOffset now)
    {
        var current = StartOf(now);
        yield return Label(current);
        var previous = current.AddMonths(-1);
        if (!IsClosed(previous, now)) yield return Label(previous);
    }
}
