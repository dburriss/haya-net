namespace Shop.Warehouse.StockReservation;

public interface IReservationEvent
{
    string OrderId { get; }
}

public record HoldPlaced(string OrderId, int Lines, DateTimeOffset ExpiresAt) : IReservationEvent;

public record HoldReleased(string OrderId, string Reason) : IReservationEvent;

public record HoldExpired(string OrderId, string Sku, int Quantity) : IReservationEvent;

public class ReservationEventLog
{
    private readonly List<IReservationEvent> _events = new();

    public IReadOnlyList<IReservationEvent> Events => _events;

    public void Add(IReservationEvent reservationEvent) => _events.Add(reservationEvent);

    public IEnumerable<HoldExpired> Expired() => _events.OfType<HoldExpired>();

    public int UnitsLostToExpiry() => Expired().Sum(e => e.Quantity);
}
