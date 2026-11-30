namespace Shop.Billing.LedgerDb;

public record IndexDefinition(string Name, string Table, string[] Columns, bool Unique = false);

/// <summary>Indexes that are created concurrently by the DBA, outside the migrations, because they take a while on the big table.</summary>
public static class OperationalIndexes
{
    public static readonly IReadOnlyList<IndexDefinition> Wanted =
    [
        new("ix_ledger_account_time", "ledger_entries", ["account", "posted_at"]),
        new("ix_ledger_reference", "ledger_entries", ["reference"]),
        new("ux_account_code", "accounts", ["code"], Unique: true)
    ];

    public static string CreateStatement(IndexDefinition index) =>
        $"create {(index.Unique ? "unique " : "")}index concurrently if not exists {index.Name} on {index.Table} ({string.Join(", ", index.Columns)});";

    public static IEnumerable<string> Script() => Wanted.Select(CreateStatement);
}
