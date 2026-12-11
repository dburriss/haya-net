using Haya;
using Orders.Core;

namespace Orders.Api;

public class Startup
{
    public void Configure()
    {
        // Wires the app. Registers the typed HTTP clients below with their base addresses, and the use cases:
        //   PaymentsClient  -> https://payments.internal   (Payments service, Finance team)
        //   WarehouseClient -> https://warehouse.internal  (Warehouse service)
        //   PlaceOrderUseCase, OrderPricing, SqlOrderStore (Postgres "orders-db")
    }
}
