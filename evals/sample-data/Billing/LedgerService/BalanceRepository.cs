using Npgsql;

namespace Shop.Billing.LedgerService;

/// <summary>Read side used by the month-end report; the write path is the entries table only.</summary>
public class BalanceRepository(NpgsqlDataSource dataSource)
{
    private const string BalancesByAccount = """
        select account, side, sum(amount_cents) as total
        from ledger_entries
        where posted_at >= @from and posted_at < @to
        group by account, side
        order by account
        """;

    private const string EntryCount = "select count(distinct reference) from ledger_entries where posted_at >= @from and posted_at < @to";

    private const string OldestBefore = """
        select reference, line_no, order_id, account, side, amount_cents, posted_at
        from ledger_entries
        where posted_at < @cutoff
        order by posted_at
        limit @batch
        """;

    public async Task<IReadOnlyList<LedgerRow>> ForPeriod(DateTimeOffset from, DateTimeOffset to)
    {
        var cmd = dataSource.CreateCommand(BalancesByAccount);
        cmd.Parameters.Add(new NpgsqlParameter("from", from));
        cmd.Parameters.Add(new NpgsqlParameter("to", to));
        await using var reader = await cmd.ExecuteReaderAsync();
        var rows = new List<LedgerRow>();
        while (await reader.ReadAsync())
            rows.Add(new LedgerRow("period-total", reader.GetFieldValue<string>(0),
                reader.GetFieldValue<string>(1) == "D" ? Side.Debit : Side.Credit, reader.GetFieldValue<long>(2)));
        return rows;
    }

    public async Task<int> CountEntries(DateTimeOffset from, DateTimeOffset to)
    {
        var cmd = dataSource.CreateCommand(EntryCount);
        cmd.Parameters.Add(new NpgsqlParameter("from", from));
        cmd.Parameters.Add(new NpgsqlParameter("to", to));
        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? (int)reader.GetFieldValue<long>(0) : 0;
    }

    public async Task<IReadOnlyList<string>> OldestReferences(DateTimeOffset cutoff, int batch)
    {
        var cmd = dataSource.CreateCommand(OldestBefore);
        cmd.Parameters.Add(new NpgsqlParameter("cutoff", cutoff));
        cmd.Parameters.Add(new NpgsqlParameter("batch", batch));
        await using var reader = await cmd.ExecuteReaderAsync();
        var refs = new List<string>();
        while (await reader.ReadAsync()) refs.Add(reader.GetFieldValue<string>(0));
        return refs.Distinct().ToList();
    }
}
