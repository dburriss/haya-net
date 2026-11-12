using System.Diagnostics.Metrics;

namespace Shop.Notifications.SmsGateway;

public static class SmsTelemetry
{
    public static readonly Meter Meter = new("Shop.Notifications.SmsGateway", "1.0");

    public static readonly Counter<long> Outcomes = Meter.CreateCounter<long>("sms.outcomes");
    public static readonly Counter<long> Segments = Meter.CreateCounter<long>("sms.segments");

    public static void Record(SmsGatewayResponse response, int segments)
    {
        Outcomes.Add(1, new KeyValuePair<string, object?>("outcome", response.Outcome.ToString()));
        if (response.Outcome == SmsOutcome.Accepted) Segments.Add(segments);
    }
}
