namespace Shop.Notifications.SmsGateway;

public record InboundReply(string From, string Body, DateTimeOffset ReceivedAt);

public record StatusPageModel(string QuietHours, int PromotionalPerDay, SmsSummary Today, bool DryRun);

/// <summary>Handlers for the operator status page and for replies that come back from the provider's webhook.</summary>
public class SmsOperationsHandlers(IMessageLedger ledger, SmsOptions options, SmsEventBuffer events, TimeProvider clock)
{
    private readonly HashSet<string> _optedOut = new();

    public bool IsOptedOut(string phone) => _optedOut.Contains(phone.Normalised());

    public async Task<StatusPageModel> StatusPage(CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var entries = await ledger.ReadDay(today, ct);
        var window = $"{options.QuietHoursStart}-{options.QuietHoursEnd}";
        return new StatusPageModel(window, options.PromotionalPerDay, SmsMapper.Summarise(entries), options.Flags.DryRun);
    }

    public (int Status, string Message) HandleReply(InboundReply reply)
    {
        if (!OptOut.IsOptOutReply(reply.Body)) return (204, "ignored");

        _optedOut.Add(reply.From.Normalised());
        events.Add(new SmsDropped("inbound", "opted out", clock.GetUtcNow()));
        return (200, "You will no longer receive texts from us.");
    }

    public void EnsureCanSend(SmsGatewayRequest request)
    {
        if (request.IsPromotional() && IsOptedOut(request.To))
            throw new RecipientOptedOutException(request.To);
    }

    public SmsGatewayRequest Prepare(SmsGatewayRequest request) =>
        options.Flags.AppendOptOutText && request.IsPromotional() ? request.WithFooter(OptOut.Footer) : request;
}

public static class SmsRoutes
{
    public const string Send = "sms";
    public const string Status = "status";
    public const string Inbound = "webhooks/twilio/inbound";
    public const string Delivery = "webhooks/twilio/delivery";
}
