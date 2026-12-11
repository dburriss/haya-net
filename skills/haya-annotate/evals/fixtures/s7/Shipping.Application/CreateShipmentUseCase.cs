using Shipping.Domain;

namespace Shipping.Application;

public class CreateShipmentUseCase(ShippingAddressValidator validator, CarrierSelectionPolicy policy,
    ICarrierGateway carrier, IShipmentStore store)
{
    // Creates a shipment for an order: validate the address, ask the carrier for rates, choose one, buy the label,
    // then save the shipment. Called by the shipments controller, which only passes the request through.
    public async Task<Shipment?> Create(Guid orderId, Address to, decimal kg, bool urgent)
    {
        if (!validator.IsValid(to)) return null;
        var rate = policy.Choose(await carrier.Rates(to, kg), kg, urgent);
        await carrier.BuyLabel(orderId, to, rate);
        var shipment = new Shipment(Guid.NewGuid(), orderId, to, rate.Carrier, "Created");
        await store.Save(shipment);
        return shipment;
    }
}
