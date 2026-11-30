namespace Shop.Billing.FraudCheck;

public record FraudHealth(bool Ok, bool ModelReachable, int Failures);

public class FraudHealthCheck(ModelBreaker breaker)
{
    public FraudHealth Check(DateTimeOffset now) => new(!breaker.IsOpen(now), !breaker.IsOpen(now), breaker.Failures);
}
