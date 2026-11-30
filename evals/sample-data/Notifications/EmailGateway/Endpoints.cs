namespace Shop.Notifications.EmailGateway;

public record BounceWebhookResult(int Read, int Suppressed);

public record EmailStatusModel(EmailSummary Summary, int Parked, bool Sandbox);

/// <summary>Handlers for the operator page and for the provider's bounce webhook.</summary>
public class EmailOperationsHandlers(
    IEmailLedger ledger, BounceIngestJob bounces, ResendQueue queue, AttachmentPolicy attachments, EmailOptions options)
{
    public async Task<EmailStatusModel> Status(CancellationToken ct = default)
    {
        var entries = await ledger.ReadAll(ct);
        return new EmailStatusModel(EmailMapper.Summarise(entries), queue.Count, options.Flags.SandboxMode);
    }

    public BounceWebhookResult Bounce(string body)
    {
        var lines = body.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var suppressed = bounces.Ingest(lines);
        return new BounceWebhookResult(lines.Length, suppressed.Count);
    }

    public (int Status, string Message) CheckAttachments(EmailGatewayRequest request, IReadOnlyDictionary<string, long> sizes)
    {
        var refs = request.Attachments ?? [];
        var infos = refs.Select(r => EmailMapper.ToInfo(r, sizes.GetValueOrDefault(r.StorageKey))).ToList();
        if (infos.Count == 0) return (200, "no attachments");

        try
        {
            attachments.Check(infos);
            return (200, "ok");
        }
        catch (AttachmentRejectedException ex)
        {
            return (413, ex.Message);
        }
    }

    public bool Park(EmailGatewayRequest request)
    {
        var parked = queue.Park(request);
        if (parked) EmailTelemetry.Parked.Add(1);
        return parked;
    }
}

public static class EmailRoutes
{
    public const string Send = "email";
    public const string Status = "status";
    public const string BounceFeed = "webhooks/sendgrid/events";
}
