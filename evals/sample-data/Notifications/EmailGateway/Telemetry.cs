using System.Diagnostics.Metrics;

namespace Shop.Notifications.EmailGateway;

public static class EmailTelemetry
{
    public static readonly Meter Meter = new("Shop.Notifications.EmailGateway", "1.0");

    public static readonly Counter<long> Outcomes = Meter.CreateCounter<long>("email.outcomes");
    public static readonly Counter<long> Parked = Meter.CreateCounter<long>("email.parked");
    public static readonly Histogram<double> AttachmentBytes = Meter.CreateHistogram<double>("email.attachment_bytes");

    public static void Record(EmailGatewayResponse response) =>
        Outcomes.Add(1, new KeyValuePair<string, object?>("outcome", response.Outcome.ToString()));
}
