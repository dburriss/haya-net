namespace Shop.Storefront.MobileBff;

public abstract class MobileBffException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

public class UpgradeRequiredException(string version) : MobileBffException("upgrade_required", $"App version {version} is no longer supported");

public class RateLimitedException(TimeSpan retryAfter) : MobileBffException("rate_limited", "Too many requests")
{
    public TimeSpan RetryAfter { get; } = retryAfter;
}

public class SessionLapsedException() : MobileBffException("session_lapsed", "Sign in again");

public record ErrorEnvelope(string Code, string Message, int? RetryAfterSeconds)
{
    public static ErrorEnvelope From(MobileBffException error) =>
        new(error.Code, error.Message, error is RateLimitedException limited ? (int)Math.Ceiling(limited.RetryAfter.TotalSeconds) : null);
}
