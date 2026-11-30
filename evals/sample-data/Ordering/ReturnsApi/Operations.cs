using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Shop.Ordering.ReturnsApi;

public enum Readiness
{
    Ready,
    NotReady
}

public record ReadinessReport(Readiness State, IReadOnlyList<string> Problems);

/// <summary>Not ready while the refund service is rejecting most of what we send it.</summary>
public class RefundAcceptanceProbe(Queue<bool> recentAccepted)
{
    public ReadinessReport Check()
    {
        if (recentAccepted.Count < 10) return new ReadinessReport(Readiness.Ready, []);
        var rejected = recentAccepted.Count(a => !a);
        return rejected * 2 > recentAccepted.Count
            ? new ReadinessReport(Readiness.NotReady, [$"{rejected} of the last {recentAccepted.Count} refunds were rejected"])
            : new ReadinessReport(Readiness.Ready, []);
    }
}

public static class ReturnsTelemetry
{
    public const string Name = "Shop.Ordering.Returns";
    public static readonly ActivitySource Source = new(Name);
    private static readonly Meter Meter = new(Name);

    public static readonly Counter<long> Requested = Meter.CreateCounter<long>("returns.requested");
    public static readonly Counter<long> Rejected = Meter.CreateCounter<long>("returns.rejected");
    public static readonly Counter<long> ErpFailures = Meter.CreateCounter<long>("returns.erp_failures");
    public static readonly Histogram<long> RefundCents = Meter.CreateHistogram<long>("returns.refund_cents");
}

public class ReturnRuleException(string message, string code) : Exception(message)
{
    public string Code { get; } = code;
}

public class WindowClosedException(int days) : ReturnRuleException($"The {days} day window has passed", "window_closed");

public class TooManyOpenReturnsException(string customerId) : ReturnRuleException($"Customer {customerId} has too many open returns", "too_many_open");

public static class ReturnEvents
{
    public record Requested(string ReturnId, string OrderId, ReturnReason Reason, DateTimeOffset At);
    public record Refunded(string ReturnId, long AmountCents, DateTimeOffset At);
    public record Rejected(string ReturnId, string Why, DateTimeOffset At);
}

/// <summary>Creates a prepaid label request when the toggle is on; returns null otherwise.</summary>
public class LabelPlanner(ReturnsOptions options)
{
    public LabelRequest? Plan(ReturnRequest request, DateTimeOffset now) =>
        options.Features.PrepaidLabels
            ? new LabelRequest(request.Id, options.Labels.Carrier, now.AddDays(options.Labels.ValidDays))
            : null;
}

public record LabelRequest(string ReturnId, string Carrier, DateTimeOffset ValidUntil);

public static class ReasonText
{
    public static string For(ReturnReason reason) => reason switch
    {
        ReturnReason.Faulty => "Item arrived faulty or stopped working",
        ReturnReason.WrongItem => "We sent a different item",
        ReturnReason.ChangedMind => "Customer changed their mind",
        _ => "Other"
    };

    public static ReturnReason Parse(string? text) =>
        Enum.TryParse<ReturnReason>(text, ignoreCase: true, out var r) ? r : ReturnReason.Other;
}

public static class ReturnRequestExtensions
{
    public static bool IsOpen(this ReturnRequest request) => request.State == ReturnState.Accepted;

    public static bool IsClosed(this ReturnRequest request) => !request.IsOpen();

    public static ReturnRequest With(this ReturnRequest request, ReturnState state) => request with { State = state };
}

public static class LegacyReturnCodes
{
    /// <summary>The old ERP used numeric reason codes; some archived returns still carry them.</summary>
    [Obsolete("Archived returns only. New returns use ReturnReason names.")]
    public static ReturnReason FromCode(int code) => code switch
    {
        1 => ReturnReason.Faulty,
        2 => ReturnReason.WrongItem,
        3 => ReturnReason.ChangedMind,
        _ => ReturnReason.Other
    };
}

public class RefundAudit
{
    private readonly List<(string ReturnId, long Cents, DateTimeOffset At)> _entries = new();

    public void Add(string returnId, long cents, DateTimeOffset at) => _entries.Add((returnId, cents, at));

    public long TotalSince(DateTimeOffset since) => _entries.Where(e => e.At >= since).Sum(e => e.Cents);
}
