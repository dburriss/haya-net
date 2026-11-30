namespace Shop.Warehouse.PickingApp;

public interface IPickEvent
{
    string OrderId { get; }
    DateTimeOffset At { get; }
}

public record PickStarted(string OrderId, string PickerId, DateTimeOffset At) : IPickEvent;

public record LineShorted(string OrderId, string Sku, string Reason, DateTimeOffset At) : IPickEvent;

public record PickFinished(string OrderId, int Units, DateTimeOffset At) : IPickEvent;

public class PickEventTrail
{
    private readonly List<IPickEvent> _events = new();

    public void Record(IPickEvent pickEvent) => _events.Add(pickEvent);

    public IEnumerable<LineShorted> Shorts() => _events.OfType<LineShorted>();

    public TimeSpan? Duration(string orderId)
    {
        var started = _events.OfType<PickStarted>().FirstOrDefault(e => e.OrderId == orderId);
        var finished = _events.OfType<PickFinished>().FirstOrDefault(e => e.OrderId == orderId);
        return started is null || finished is null ? null : finished.At - started.At;
    }
}
