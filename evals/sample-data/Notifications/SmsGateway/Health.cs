namespace Shop.Notifications.SmsGateway;

public record GatewayHealth(bool Healthy, string Summary);

public class SmsGatewayHealth(DeferredTextQueue queue, SmsEventBuffer events)
{
    // A long deferred backlog outside of quiet hours means the flush loop has stopped.
    private const int BacklogWarning = 5_000;

    public GatewayHealth Check()
    {
        if (queue.Count > BacklogWarning)
            return new GatewayHealth(false, $"{queue.Count} texts are waiting to be released");
        if (events.DroppedCount > 100)
            return new GatewayHealth(false, $"{events.DroppedCount} texts were dropped");
        return new GatewayHealth(true, "ok");
    }
}
