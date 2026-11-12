namespace Shop.Billing.PaymentGateway;

public abstract class GatewayException(string message, Exception? inner = null) : Exception(message, inner);

public class ProviderUnavailableException(string provider, Exception? inner = null) : GatewayException($"{provider} unavailable", inner)
{
    public string Provider { get; } = provider;
}

public class UnknownAuthorisationException(string id) : GatewayException($"No authorisation {id}");

public class CaptureWindowExpiredException(string id, DateTimeOffset expiredAt) : GatewayException($"Authorisation {id} lapsed at {expiredAt:u}")
{
    public DateTimeOffset ExpiredAt { get; } = expiredAt;
}
