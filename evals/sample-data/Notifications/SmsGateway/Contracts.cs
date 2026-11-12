namespace Shop.Notifications.SmsGateway;

public enum SmsCategory
{
    Transactional,
    Promotional
}

// Promotional texts are subject to quiet hours and the frequency cap; transactional texts are not.
public sealed record SmsGatewayRequest(
    string RequestId,
    string To,
    string Body,
    SmsCategory Category,
    string TimeZone = "Europe/Amsterdam");

public enum SmsOutcome
{
    Accepted,
    Deferred,
    Throttled,
    Rejected
}

public sealed record SmsGatewayResponse(
    string RequestId,
    SmsOutcome Outcome,
    string? ProviderSid = null,
    DateTimeOffset? NotBefore = null,
    string? Reason = null)
{
    public static SmsGatewayResponse Accepted(string requestId, string sid) =>
        new(requestId, SmsOutcome.Accepted, ProviderSid: sid);

    public static SmsGatewayResponse Deferred(string requestId, DateTimeOffset notBefore) =>
        new(requestId, SmsOutcome.Deferred, NotBefore: notBefore, Reason: "Held until the quiet hours end");

    public static SmsGatewayResponse Throttled(string requestId) =>
        new(requestId, SmsOutcome.Throttled, Reason: "Promotional limit reached for this number");

    public static SmsGatewayResponse Rejected(string requestId, string reason) =>
        new(requestId, SmsOutcome.Rejected, Reason: reason);
}
