using Haya;

[assembly: App(
    Name = "StockDb",
    Description = "Store for stock",
    System = "Warehouse",
    Repository = "shop/stockdb",
    Owner = "Warehouse team",
    Technology = "PostgreSQL",
    Kind = AppKind.Database,
    Lifecycle = "production",
    Tier = "1",
    Tags = new[] { "inventory", "storage" })]

namespace Shop.Warehouse.StockDb;

/// <summary>Schema of the stock database: on-hand levels, open reservations and the migrations that created them.</summary>
[Responsibility(Description = "Stores stock levels and reservations")]
public class StockDb
{
    public static IReadOnlyList<Migration> Migrations { get; } = new[]
    {
        new Migration(1, "create stock items", """
            create table stock_items (
              sku text primary key,
              on_hand int not null default 0 check (on_hand >= 0),
              reserved int not null default 0 check (reserved >= 0),
              updated_at timestamptz not null default now()
            );
            """),
        new Migration(2, "create reservations", """
            create table stock_reservations (
              order_id text not null,
              sku text not null references stock_items(sku),
              quantity int not null check (quantity > 0),
              expires_at timestamptz not null,
              primary key (order_id, sku)
            );
            """),
        new Migration(3, "reserved never above on hand", """
            alter table stock_items
              add constraint reserved_within_on_hand check (reserved <= on_hand);
            """),
        new Migration(4, "index reservation expiry", "create index ix_reservations_expiry on stock_reservations (expires_at);")
    };

    public static int CurrentVersion => Migrations.Max(m => m.Version);
}
