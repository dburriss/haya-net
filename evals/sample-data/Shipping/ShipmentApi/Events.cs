namespace Shop.Shipping.ShipmentApi;

public interface IShipmentEvent
{
    Guid ShipmentId { get; }
    DateTimeOffset At { get; }
}

public record ShipmentBooked(Guid ShipmentId, string OrderId, DateTimeOffset At) : IShipmentEvent;

public record ShipmentStatusChanged(Guid ShipmentId, ShipmentStatus From, ShipmentStatus To, DateTimeOffset At) : IShipmentEvent;

public record ShipmentStuck(Guid ShipmentId, ShipmentStatus Status, TimeSpan Age, DateTimeOffset At) : IShipmentEvent;

public class ShipmentEventOutbox
{
    private readonly List<IShipmentEvent> _pending = new();

    public int Count => _pending.Count;

    public void Add(IShipmentEvent shipmentEvent) => _pending.Add(shipmentEvent);

    public IReadOnlyList<IShipmentEvent> TakeBatch(int size)
    {
        var batch = _pending.Take(size).ToList();
        _pending.RemoveRange(0, batch.Count);
        return batch;
    }
}
