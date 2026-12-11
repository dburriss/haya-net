using Shipping.Infrastructure;

namespace Shipping.Api;

public class Startup
{
    public void Configure()
    {
        // Wires the app: calls InfrastructureModule.Register(), registers the use cases and policy, maps the
        // controllers, and subscribes ShipmentStatusHandler to the Kafka topic "carrier.status-updated"
        // (broker kafka.internal:9092, group "shipping-api").
        InfrastructureModule.Register();
    }
}
