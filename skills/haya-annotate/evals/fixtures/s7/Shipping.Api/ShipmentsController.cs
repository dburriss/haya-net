using Shipping.Application;
using Shipping.Domain;

namespace Shipping.Api;

public class ShipmentsController(ShipmentService shipments)
{
    // POST /shipments and GET /shipments/{id}: used by warehouse operators through the Warehouse Portal.
    // Only translates HTTP to a call on ShipmentService, which hands over to the use case.
    public Task<Shipment?> Post(Guid orderId, Address to, decimal kg, bool urgent) => shipments.Create(orderId, to, kg, urgent);

    public Task<Shipment?> Get(Guid id) => shipments.Find(id);
}
