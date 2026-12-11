using Shipping.Application;

namespace Shipping.Api;

public class ShipmentStatusHandler(UpdateShipmentStatusUseCase update)
{
    // Consumes status messages from the Kafka topic "carrier.status-updated".
    // Thin: hands the shipment id and status to UpdateShipmentStatusUseCase, which does the work.
    public Task Handle(Guid shipmentId, string status) => update.Update(shipmentId, status);
}
