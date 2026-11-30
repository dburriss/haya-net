namespace Shop.Billing.LedgerService;

public record MonthEndReport(string Period, int Entries, IReadOnlyList<AccountBalance> Balances, bool Balanced);

/// <summary>Month-end report: totals per account, and a check that the whole period nets to zero.</summary>
public class MonthEndJob(BalanceRepository balances, PeriodCalendar calendar)
{
    public async Task<MonthEndReport> Run(DateTimeOffset periodMoment)
    {
        var from = PeriodCalendar.StartOf(periodMoment);
        var to = from.AddMonths(1);
        var rows = await balances.ForPeriod(from, to);
        var count = await balances.CountEntries(from, to);

        var debits = rows.Where(r => r.Side == Side.Debit).Sum(r => r.AmountCents);
        var credits = rows.Where(r => r.Side == Side.Credit).Sum(r => r.AmountCents);
        return new MonthEndReport(calendar.Label(from), count, TrialBalance.From(rows), debits == credits);
    }
}

/// <summary>Moves old entries to cold storage in batches.</summary>
public class ArchiveJob(BalanceRepository balances, ArchiveOptions options)
{
    public DateTimeOffset CutoffFor(DateTimeOffset now) => PeriodCalendar.StartOf(now).AddMonths(-options.HotMonths);

    public async Task<int> Plan(DateTimeOffset now)
    {
        var refs = await balances.OldestReferences(CutoffFor(now), options.BatchSize);
        return refs.Count;
    }
}
