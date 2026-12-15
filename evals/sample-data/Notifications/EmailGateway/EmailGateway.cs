using System.Net.Http.Json;
using Haya;

[assembly: App(
    Name = "EmailGateway",
    Description = "Sends email to customers",
    System = "Notifications",
    Repository = "shop/emailgateway",
    Owner = "Notifications team",
    Technology = ".NET 10",
    Kind = AppKind.Api,
    Lifecycle = "production",
    Tier = "2",
    Tags = new[] { "email", "external-integration", "pii" })]

[assembly: Haya.System("Notifications",
    Description = "Sends customers email and SMS about their orders",
    Owner = "Notifications team")]

namespace Shop.Notifications.EmailGateway;

[Responsibility(Description = "Sends transactional email")]
public class EmailGateway(SendGridClient sendGrid)
{
    // A request id seen again inside this window is answered as a duplicate and is not sent twice.
    private readonly DeduplicationWindow _recentRequests = new(TimeSpan.FromHours(24));
    private readonly SuppressionList _suppressed = new();

    public async Task<EmailGatewayResponse> Send(EmailGatewayRequest request, CancellationToken ct = default)
    {
        var problems = EmailGatewayRequestValidator.Validate(request);
        if (problems.Count > 0)
            return EmailGatewayResponse.Rejected(request.RequestId, string.Join("; ", problems));

        if (_suppressed.Contains(request.To))
            return EmailGatewayResponse.Suppressed(request.RequestId);

        if (!_recentRequests.TryClaim(request.RequestId, DateTimeOffset.UtcNow))
            return EmailGatewayResponse.Duplicate(request.RequestId);

        try
        {
            var message = EmailMessage.From(request);
            var receipt = await sendGrid.Deliver(message, ct);
            return EmailGatewayResponse.Accepted(request.RequestId, receipt.MessageId);
        }
        catch (EmailProviderException)
        {
            // The provider gave up, so the caller is free to submit the same request again.
            _recentRequests.Release(request.RequestId);
            throw;
        }
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Protocol = "HTTPS",
    DataDescription = "Deliver email",
    Description = "Email delivery provider",
    System = "SendGrid",
    Relationship = Relationship.External)]
public class SendGridClient(HttpClient http)
{
    private const int MaxAttempts = 4;
    private static readonly TimeSpan FirstDelay = TimeSpan.FromMilliseconds(500);
    private static readonly int[] BusyStatuses = [429, 500, 502, 503, 504];

    public async Task<SendGridReceipt> Deliver(EmailMessage message, CancellationToken ct)
    {
        var payload = SendGridPayload.FromMessage(message);
        for (var attempt = 1; ; attempt++)
        {
            using var response = await http.PostAsJsonAsync("v3/mail/send", payload, ct);
            if (response.IsSuccessStatusCode)
            {
                var id = response.Headers.TryGetValues("X-Message-Id", out var ids) ? ids.First() : message.RequestId;
                return new SendGridReceipt(id);
            }

            if (!BusyStatuses.Contains((int)response.StatusCode) || attempt == MaxAttempts)
                throw new EmailProviderException($"SendGrid answered {(int)response.StatusCode} on attempt {attempt}");

            await Task.Delay(BackoffFor(attempt), ct);
        }
    }

    // The wait doubles after every busy answer: 500 ms, then 1 s, then 2 s.
    public static TimeSpan BackoffFor(int attempt) =>
        TimeSpan.FromMilliseconds(FirstDelay.TotalMilliseconds * Math.Pow(2, attempt - 1));
}
