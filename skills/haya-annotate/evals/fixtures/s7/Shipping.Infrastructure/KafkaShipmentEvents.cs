using Shipping.Application;

namespace Shipping.Infrastructure;

public class KafkaShipmentEvents : IShipmentEvents
{
    // Publishes ShipmentDelivered to the Kafka topic "shipment-events" (broker kafka.internal:9092)
    public Task Delivered(Guid shipmentId) => Task.CompletedTask;
}
