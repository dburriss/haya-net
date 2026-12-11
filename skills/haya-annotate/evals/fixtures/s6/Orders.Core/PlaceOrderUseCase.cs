namespace Orders.Core;

public class PlaceOrderUseCase(IOrderStore store, IWarehouseGateway warehouse, IPaymentsGateway payments, OrderPricing pricing)
{
    // Places an order: reserve the stock, price it, charge the customer, then save it.
    // Called by the API's controller, which only passes the request through.
    public async Task<Order?> Place(string sku, int qty)
    {
        if (!await warehouse.Reserve(sku, qty)) return null;
        var order = new Order(Guid.NewGuid(), sku, qty, pricing.Total(sku, qty));
        if (!await payments.Charge(order.Id, order.Total)) return null;
        await store.Save(order);
        return order;
    }
}
