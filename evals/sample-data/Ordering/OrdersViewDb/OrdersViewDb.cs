using Haya;

[assembly: App(
    Name = "OrdersViewDb",
    Description = "Store for the order read model",
    System = "Ordering",
    Repository = "shop/ordersviewdb",
    Owner = "Ordering team",
    Technology = "PostgreSQL",
    Kind = AppKind.Database,
    Lifecycle = "production",
    Tier = "2",
    Tags = new[] { "cqrs", "storage" })]

namespace Shop.Ordering.OrdersViewDb;

/// <summary>Schema of the denormalised order read model.</summary>
[Responsibility(Description = "Stores the order read model")]
public class OrdersViewDb
{
    public const string Table = "order_summaries";

    public static readonly string CreateTable = $"""
        create table {Table} (
          order_id uuid primary key,
          customer_id text not null,
          status text not null,
          line_count int not null,
          total_cents bigint not null,
          last_event_at timestamptz not null,
          last_event_offset bigint not null
        );
        create index ix_{Table}_customer on {Table} (customer_id, last_event_at desc);
        """;

    public static readonly string Upsert = $"""
        insert into {Table} (order_id, customer_id, status, line_count, total_cents, last_event_at, last_event_offset)
        values (@id, @customer, @status, @lines, @total, @at, @offset)
        on conflict (order_id) do update set status = excluded.status, line_count = excluded.line_count,
          total_cents = excluded.total_cents, last_event_at = excluded.last_event_at, last_event_offset = excluded.last_event_offset
        where {Table}.last_event_offset < excluded.last_event_offset;
        """;
}
