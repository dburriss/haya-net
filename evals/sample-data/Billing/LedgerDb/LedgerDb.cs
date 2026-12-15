using Haya;

[assembly: App(
    Name = "LedgerDb",
    Description = "Store for the ledger",
    System = "Billing",
    Repository = "shop/ledgerdb",
    Owner = "Billing team",
    Technology = "PostgreSQL",
    Kind = AppKind.Database,
    Lifecycle = "production",
    Tier = "1",
    Tags = new[] { "finance", "audit", "storage" })]

namespace Shop.Billing.LedgerDb;

/// <summary>Schema of the ledger database: one row per entry line, never updated or deleted.</summary>
[Responsibility(Description = "Stores ledger entries")]
public class LedgerDb
{
    public static IReadOnlyList<Migration> Migrations { get; } = new[]
    {
        new Migration(1, "create ledger entries", """
            create table ledger_entries (
              reference text not null,
              line_no int not null,
              order_id text not null,
              account text not null,
              side char(1) not null check (side in ('D', 'C')),
              amount_cents bigint not null check (amount_cents > 0),
              posted_at timestamptz not null,
              primary key (reference, line_no)
            );
            """),
        new Migration(2, "index by order", "create index ix_ledger_order on ledger_entries (order_id, posted_at);"),
        new Migration(3, "freeze rows", """
            create function ledger_freeze() returns trigger as $$
            begin
              raise exception 'ledger rows are final, post a correcting entry instead';
            end;
            $$ language plpgsql;
            create trigger ledger_entries_freeze before update or delete on ledger_entries
              for each row execute function ledger_freeze();
            """)
    };

    public static int CurrentVersion => Migrations.Max(m => m.Version);
}
