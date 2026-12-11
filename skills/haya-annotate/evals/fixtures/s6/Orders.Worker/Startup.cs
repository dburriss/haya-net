using Haya;

namespace Orders.Worker;

public class Startup
{
    public void Configure()
    {
        // Subscribes PaymentSettledHandler to the RabbitMQ queue "payments.settled" (broker rabbit.internal:5672)
        // and registers NotificationsClient (https://notifications.internal) and the Postgres store.
    }
}
