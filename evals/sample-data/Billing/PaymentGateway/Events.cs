namespace Shop.Billing.PaymentGateway;

public interface IChargeEvent
{
    string ChargeRef { get; }
    DateTimeOffset At { get; }
}

public record ChargeAuthorised(string ChargeRef, long AmountCents, DateTimeOffset At) : IChargeEvent;

public record ChargeCaptured(string ChargeRef, long AmountCents, DateTimeOffset At) : IChargeEvent;

public record ChargeRefunded(string ChargeRef, DateTimeOffset At) : IChargeEvent;

public record AuthorisationLapsed(string ChargeRef, DateTimeOffset At) : IChargeEvent;

public class ChargeEventLog
{
    private readonly List<IChargeEvent> _events = [];

    public void Append(IChargeEvent e) => _events.Add(e);

    public IReadOnlyList<IChargeEvent> For(string chargeRef) => _events.Where(e => e.ChargeRef == chargeRef).OrderBy(e => e.At).ToList();

    public int Count => _events.Count;
}
