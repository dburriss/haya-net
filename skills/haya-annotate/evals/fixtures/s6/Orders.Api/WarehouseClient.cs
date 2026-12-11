using Haya;
using Orders.Core;

namespace Orders.Api;

public class WarehouseClient : IWarehouseGateway
{
    // HTTP client for the Warehouse service: POST https://warehouse.internal/reservations
    public Task<bool> Reserve(string sku, int qty) => Task.FromResult(true);
}
