using Shipping.Domain;

namespace Shipping.Application;

public class ShipmentService(CreateShipmentUseCase create, IShipmentStore store)
{
    // Facade over the use case and the store so callers have one thing to inject. No logic of its own.
    public Task<Shipment?> Create(Guid orderId, Address to, decimal kg, bool urgent) => create.Create(orderId, to, kg, urgent);

    public Task<Shipment?> Find(Guid id) => store.Find(id);
}
