using Haya;
using Orders.Core;

namespace Orders.Api;

public class OrdersController(PlaceOrderUseCase placeOrder, IOrderStore store)
{
    // POST /orders and GET /orders/{id}: called by the storefront web app and by shoppers' mobile app.
    // Only translates HTTP to a use case call; the logic is in PlaceOrderUseCase.
    public Task<Order?> Post(string sku, int qty) => placeOrder.Place(sku, qty);

    public Task<Order?> Get(Guid id) => store.Find(id);
}
