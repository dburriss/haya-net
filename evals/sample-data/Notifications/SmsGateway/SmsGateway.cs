using Haya;
using Twilio.Rest.Api;

[assembly: App(
    Name = "SmsGateway",
    Description = "Sends text messages to customers",
    System = "Notifications",
    Repository = "shop/smsgateway",
    Owner = "Notifications team",
    Technology = ".NET 10",
    Kind = AppKind.Api,
    Lifecycle = "production",
    Tier = "3",
    Tags = new[] { "sms", "external-integration", "pii" })]

namespace Shop.Notifications.SmsGateway;

[Responsibility(Description = "Sends text messages")]
public class SmsGateway(TwilioClient twilio)
{
    private readonly FrequencyCap _promotionalCap = new(maxMessages: 2, window: TimeSpan.FromHours(24));

    public async Task<SmsGatewayResponse> Send(SmsGatewayRequest request, CancellationToken ct = default)
    {
        var problems = SmsRequestValidator.Validate(request);
        if (problems.Count > 0)
            return SmsGatewayResponse.Rejected(request.RequestId, string.Join("; ", problems));

        var now = DateTimeOffset.UtcNow;
        if (request.Category == SmsCategory.Promotional)
        {
            var local = QuietHours.ToLocal(now, request.TimeZone);
            if (QuietHours.Covers(local))
                return SmsGatewayResponse.Deferred(request.RequestId, QuietHours.NextOpening(local));

            if (!_promotionalCap.TryTake(request.To, now))
                return SmsGatewayResponse.Throttled(request.RequestId);
        }

        var sid = await twilio.Send(SmsMessage.From(request), ct);
        return SmsGatewayResponse.Accepted(request.RequestId, sid);
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Protocol = "HTTPS",
    DataDescription = "Deliver sms",
    Description = "SMS delivery provider",
    System = "Twilio",
    Relationship = Relationship.External)]
public class TwilioClient(SmsClient sms)
{
    public async Task<string> Send(SmsMessage message, CancellationToken ct)
    {
        var sid = await sms.SendAsync(message.To, message.Body, ct);
        return sid;
    }
}
