using Haya;

[assembly: App(
    Name = "ShipmentDb",
    Description = "Store for shipments",
    System = "Shipping",
    Repository = "shop/shipmentdb",
    Owner = "Shipping team",
    Technology = "PostgreSQL",
    Kind = AppKind.Database,
    Lifecycle = "production",
    Tier = "1",
    Tags = new[] { "shipping", "storage", "pii" })]

namespace Shop.Shipping.ShipmentDb;

/// <summary>Schema of the shipments database: one shipment per order, its carrier booking and the last tracking poll.</summary>
[Responsibility(Description = "Stores shipments")]
public class ShipmentDb
{
    public static IReadOnlyList<Migration> Migrations { get; } = new[]
    {
        new Migration(1, "create shipments", """
            create table shipments (
              id uuid primary key,
              order_id text not null unique,
              status text not null,
              carrier text,
              tracking_number text unique,
              weight_grams int not null check (weight_grams > 0),
              created_at timestamptz not null default now()
            );
            """),
        new Migration(2, "shipment states", """
            alter table shipments
              add constraint shipments_status_known
              check (status in ('Created', 'Booked', 'Ready', 'Collected', 'Delivered', 'Exception'));
            """),
        new Migration(3, "last tracking poll", """
            alter table shipments
              add column polled_at timestamptz,
              add column last_scan text;
            """),
        new Migration(4, "index polled shipments", "create index ix_shipments_polled on shipments (polled_at);")
    };

    public static int CurrentVersion => Migrations.Max(m => m.Version);
}
