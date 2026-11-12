namespace Shop.Billing.LedgerDb;

public record AccountSeed(string Code, string Name, string Kind);

/// <summary>Reference data loaded after the migrations. Mirrors the chart of accounts the ledger service accepts.</summary>
public static class AccountSeeds
{
    public static readonly IReadOnlyList<AccountSeed> Chart =
    [
        new("clearing:card", "Card clearing", "asset"),
        new("receivable:orders", "Receivables from orders", "asset"),
        new("revenue:sales", "Sales revenue", "revenue"),
        new("refunds:customer", "Customer refunds", "liability"),
        new("fees:processing", "Payment processing fees", "expense")
    ];

    public const string CreateTable = """
        create table if not exists accounts (
          code text primary key,
          name text not null,
          kind text not null check (kind in ('asset', 'liability', 'revenue', 'expense'))
        );
        """;

    public static string InsertStatement(AccountSeed seed) =>
        $"insert into accounts (code, name, kind) values ('{seed.Code}', '{seed.Name}', '{seed.Kind}') on conflict (code) do nothing;";

    public static IEnumerable<string> Script() => Chart.Select(InsertStatement);
}
