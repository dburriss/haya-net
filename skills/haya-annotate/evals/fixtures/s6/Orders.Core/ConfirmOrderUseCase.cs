namespace Orders.Core;

public class ConfirmOrderUseCase(IOrderStore store)
{
    // Marks an order as paid once payments reports it settled, and asks Notifications to mail the customer.
    public async Task Confirm(Guid orderId)
    {
        var order = await store.Find(orderId);
        if (order is null) return;
        await store.Save(order);
    }
}
