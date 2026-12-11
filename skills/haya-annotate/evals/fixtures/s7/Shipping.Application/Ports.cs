using Shipping.Domain;

namespace Shipping.Application;

public interface IShipmentStore
{
    Task Save(Shipment shipment);
    Task<Shipment?> Find(Guid id);
}

public interface ICarrierGateway
{
    Task<IReadOnlyList<Rate>> Rates(Address to, decimal kg);
    Task<string> BuyLabel(Guid orderId, Address to, Rate rate);
}

public interface IShipmentEvents
{
    Task Delivered(Guid shipmentId);
}
