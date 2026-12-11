using Shipping.Application;
using Shipping.Domain;

namespace Shipping.Infrastructure;

public class PostgresShipmentStore : IShipmentStore
{
    // Postgres database "shipping-db" at postgres.internal:5432
    public Task Save(Shipment shipment) => Task.CompletedTask;

    public Task<Shipment?> Find(Guid id) => Task.FromResult<Shipment?>(null);
}
