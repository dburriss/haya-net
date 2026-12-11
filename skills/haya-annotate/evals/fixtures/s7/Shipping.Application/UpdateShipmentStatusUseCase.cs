namespace Shipping.Application;

public class UpdateShipmentStatusUseCase(IShipmentStore store, IShipmentEvents events)
{
    // Tracks a shipment: records the carrier's new status and, on delivery, publishes a ShipmentDelivered event.
    // Called by the status message handler, which only passes the message through.
    public async Task Update(Guid shipmentId, string status)
    {
        var s = await store.Find(shipmentId);
        if (s is null) return;
        await store.Save(s with { Status = status });
        if (status == "Delivered") await events.Delivered(shipmentId);
    }
}
