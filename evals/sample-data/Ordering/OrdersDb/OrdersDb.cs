using Haya;

[assembly: App(
    Name = "OrdersDb",
    Description = "Store for orders",
    System = "Ordering",
    Repository = "shop/ordersdb",
    Owner = "Ordering team",
    Technology = "PostgreSQL",
    Kind = AppKind.Database,
    Lifecycle = "production",
    Tier = "1",
    Tags = new[] { "orders", "pii", "storage" })]

namespace Shop.Ordering.OrdersDb;

/// <summary>Schema of the orders database: tables, indexes and the migrations that created them.</summary>
[Responsibility(Description = "Stores orders")]
public class OrdersDb
{
    public static IReadOnlyList<Migration> Migrations { get; } = new[]
    {
        new Migration(1, "create orders", """
            create table orders (
              id uuid primary key,
              customer_id text not null,
              status text not null,
              currency char(3) not null,
              total_cents bigint not null,
              placed_at timestamptz not null,
              version int not null default 0
            );
            """),
        new Migration(2, "create order lines", """
            create table order_lines (
              order_id uuid not null references orders(id),
              sku text not null,
              quantity int not null check (quantity > 0),
              unit_price_cents bigint not null,
              primary key (order_id, sku)
            );
            """),
        new Migration(3, "index customer orders", "create index ix_orders_customer on orders (customer_id, placed_at desc);"),
        new Migration(4, "idempotency keys", """
            create table order_requests (
              request_key text primary key,
              order_id uuid not null references orders(id),
              created_at timestamptz not null default now()
            );
            """)
    };

    public static int CurrentVersion => Migrations.Max(m => m.Version);
}
