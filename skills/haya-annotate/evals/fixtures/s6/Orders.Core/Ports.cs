namespace Orders.Core;

public record Order(Guid Id, string Sku, int Qty, decimal Total);

public interface IOrderStore
{
    Task Save(Order order);
    Task<Order?> Find(Guid id);
}

public interface IPaymentsGateway
{
    Task<bool> Charge(Guid orderId, decimal amount);
}

public interface IWarehouseGateway
{
    Task<bool> Reserve(string sku, int qty);
}
