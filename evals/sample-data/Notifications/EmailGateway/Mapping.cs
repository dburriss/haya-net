namespace Shop.Notifications.EmailGateway;

public record EmailSummary(int Accepted, int Duplicates, int Suppressed, int Rejected);

public record EmailSnapshot(string RequestId, EmailOutcome Outcome, DateTimeOffset At);

public record EmailView(string To, string Subject, string Outcome);

public static class EmailMapper
{
    public static EmailLedgerEntry ToEntry(EmailGatewayRequest request, EmailGatewayResponse response, DateTimeOffset now) =>
        new(request.RequestId, request.To.Trim().ToLowerInvariant(), response.Outcome, now);

    public static EmailSummary Summarise(IEnumerable<EmailLedgerEntry> entries)
    {
        var all = entries.ToList();
        return new EmailSummary(
            all.Count(e => e.Outcome == EmailOutcome.Accepted),
            all.Count(e => e.Outcome == EmailOutcome.Duplicate),
            all.Count(e => e.Outcome == EmailOutcome.Suppressed),
            all.Count(e => e.Outcome == EmailOutcome.Rejected));
    }

    public static EmailView ToView(EmailMessage message, EmailOutcome outcome) =>
        new(MaskAddress(message.To), message.Subject, outcome.ToString());

    public static string MaskAddress(string address)
    {
        var at = address.IndexOf('@');
        return at <= 1 ? address : address[0] + new string('*', at - 1) + address[at..];
    }

    public static AttachmentInfo ToInfo(EmailAttachmentRef reference, long bytes) =>
        new(reference.FileName, reference.ContentType, bytes);
}
