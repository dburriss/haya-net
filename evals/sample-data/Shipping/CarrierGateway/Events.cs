namespace Shop.Shipping.CarrierGateway;

public interface IBookingEvent
{
    string OrderId { get; }
    DateTimeOffset At { get; }
}

public record ParcelBooked(string OrderId, Carrier Carrier, string TrackingNumber, DateTimeOffset At) : IBookingEvent;

public record CarrierFellBack(string OrderId, Carrier From, Carrier To, DateTimeOffset At) : IBookingEvent;

public record BookingFailed(string OrderId, string Reason, DateTimeOffset At) : IBookingEvent;

public class BookingEventStream
{
    private readonly List<IBookingEvent> _events = new();

    public void Append(IBookingEvent bookingEvent) => _events.Add(bookingEvent);

    public int FallbackCount() => _events.OfType<CarrierFellBack>().Count();

    public double FallbackRatio()
    {
        var booked = _events.OfType<ParcelBooked>().Count();
        return booked == 0 ? 0 : (double)FallbackCount() / booked;
    }
}
