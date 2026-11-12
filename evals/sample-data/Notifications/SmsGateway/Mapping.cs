namespace Shop.Notifications.SmsGateway;

public record SmsSummary(int Sent, int Deferred, int Throttled, int Rejected);

public record SmsSnapshot(string RequestId, SmsOutcome Outcome, int Segments);

public record SmsView(string Phone, string Text);

public static class SmsMapper
{
    public static LedgerEntry ToEntry(SmsGatewayRequest request, SmsGatewayResponse response, DateTimeOffset now) =>
        new(request.RequestId, request.To, response.Outcome, now);

    public static SmsSummary Summarise(IEnumerable<LedgerEntry> entries)
    {
        var all = entries.ToList();
        return new SmsSummary(
            all.Count(e => e.Outcome == SmsOutcome.Accepted),
            all.Count(e => e.Outcome == SmsOutcome.Deferred),
            all.Count(e => e.Outcome == SmsOutcome.Throttled),
            all.Count(e => e.Outcome == SmsOutcome.Rejected));
    }

    public static SmsView ToView(SmsMessage message) => new(PhoneMasks.Mask(message.To), Truncate(message.Body, 40));

    public static SmsSnapshot ToSnapshot(SmsGatewayRequest request, SmsGatewayResponse response) =>
        new(request.RequestId, response.Outcome, SegmentCounter.Count(request.Body.Trim()).Segments);

    private static string Truncate(string text, int max) => text.Length <= max ? text : text[..(max - 1)] + "…";
}
