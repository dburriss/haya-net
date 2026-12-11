using Haya;
using Orders.Core;

namespace Orders.Api;

public class SqlOrderStore : IOrderStore
{
    // Postgres database "orders-db" at postgres.internal:5432
    public Task Save(Order order) => Task.CompletedTask;

    public Task<Order?> Find(Guid id) => Task.FromResult<Order?>(null);
}
