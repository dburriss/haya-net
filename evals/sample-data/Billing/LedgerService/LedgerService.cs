using Haya;
using Npgsql;

[assembly: App(
    Name = "LedgerService",
    Description = "Double-entry ledger",
    System = "Billing",
    Repository = "shop/ledgerservice",
    Owner = "Billing team",
    Technology = ".NET 10",
    Kind = AppKind.Service,
    Lifecycle = "production",
    Tier = "1",
    Tags = new[] { "finance", "audit" })]

namespace Shop.Billing.LedgerService;

[Responsibility(Description = "Posts ledger entries")]
public class LedgerService(LedgerDbClient ledgerDb)
{
    private readonly EntryValidator _validator = new();

    /// <summary>Entry point for the gRPC call: one debit and one credit of the same amount.</summary>
    public Task<LedgerServiceReply> PostEntry(LedgerServiceRequest request) =>
        PostEntry(LedgerEntry.Simple(request.Reference, request.OrderId, request.DebitAccount, request.CreditAccount, request.AmountCents));

    public async Task<LedgerServiceReply> PostEntry(LedgerEntry entry)
    {
        var problem = _validator.Validate(entry);
        if (problem is not null) return new LedgerServiceReply { Posted = false, Problem = problem };

        var inserted = await ledgerDb.PersistEntries(new LedgerDbRequest { Entry = entry });
        return new LedgerServiceReply { Posted = inserted, Duplicate = !inserted };
    }

    public async Task<IReadOnlyList<LedgerEntry>> EntriesFor(string orderId)
    {
        var rows = await ledgerDb.ReadEntries(new LedgerDbRequest { OrderId = orderId });
        return rows
            .GroupBy(r => r.Reference)
            .Select(g => new LedgerEntry(g.Key, orderId, g.Select(r => new LedgerLine(r.Account, r.Side, r.AmountCents)).ToList()))
            .ToList();
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "PostgreSQL",
    Protocol = "PostgreSQL",
    DataDescription = "Persist entries",
    Description = "Store for the ledger",
    Name = "LedgerDb",
    System = "Billing",
    Relationship = Relationship.Internal,
    Repository = "shop/ledgerdb",
    Owner = "Billing team")]
public class LedgerDbClient(NpgsqlDataSource dataSource)
{
    // The primary key is (reference, line_no): posting the same reference again inserts nothing.
    private const string Insert = """
        insert into ledger_entries (reference, line_no, order_id, account, side, amount_cents, posted_at)
        values (@reference, @line, @order, @account, @side, @amount, now())
        on conflict (reference, line_no) do nothing
        """;

    private const string Select = """
        select reference, account, side, amount_cents from ledger_entries where order_id = @order order by posted_at, line_no
        """;

    public async Task<bool> PersistEntries(LedgerDbRequest request)
    {
        var entry = request.Entry ?? throw new ArgumentException("An entry is required", nameof(request));
        var inserted = 0;
        for (var i = 0; i < entry.Lines.Count; i++)
        {
            var cmd = dataSource.CreateCommand(Insert);
            cmd.Parameters.Add(new NpgsqlParameter("reference", entry.Reference));
            cmd.Parameters.Add(new NpgsqlParameter("line", i + 1));
            cmd.Parameters.Add(new NpgsqlParameter("order", entry.OrderId));
            cmd.Parameters.Add(new NpgsqlParameter("account", entry.Lines[i].Account));
            cmd.Parameters.Add(new NpgsqlParameter("side", entry.Lines[i].Side == Side.Debit ? "D" : "C"));
            cmd.Parameters.Add(new NpgsqlParameter("amount", entry.Lines[i].AmountCents));
            inserted += await cmd.ExecuteNonQueryAsync();
        }
        return inserted > 0;
    }

    public async Task<IReadOnlyList<LedgerRow>> ReadEntries(LedgerDbRequest request)
    {
        var cmd = dataSource.CreateCommand(Select);
        cmd.Parameters.Add(new NpgsqlParameter("order", request.OrderId));
        await using var reader = await cmd.ExecuteReaderAsync();

        var rows = new List<LedgerRow>();
        while (await reader.ReadAsync())
            rows.Add(new LedgerRow(reader.GetFieldValue<string>(0), reader.GetFieldValue<string>(1),
                reader.GetFieldValue<string>(2) == "D" ? Side.Debit : Side.Credit, reader.GetFieldValue<long>(3)));
        return rows;
    }
}
