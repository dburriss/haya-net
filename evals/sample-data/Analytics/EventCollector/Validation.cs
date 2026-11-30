using System.Text;

namespace Shop.Analytics.EventCollector;

public enum RejectionReason
{
    PayloadTooLarge,
    TimestampInFuture,
    TimestampTooOld,
    MissingKey,
    KeyMalformed
}

public sealed record ValidationOutcome(bool IsValid, IReadOnlyList<RejectionReason> Reasons)
{
    public static ValidationOutcome Ok { get; } = new(true, []);

    public static ValidationOutcome Rejected(IEnumerable<RejectionReason> reasons) => new(false, reasons.ToList());
}

/// <summary>Sanity rules applied to a parsed event before it becomes a warehouse row.</summary>
public sealed class EventValidator(Func<DateTimeOffset> clock)
{
    /// <summary>Anything bigger than a quarter of a megabyte is a bug upstream, not an event.</summary>
    public const int MaxPayloadBytes = 262_144;

    /// <summary>Senders' clocks drift; a few minutes ahead is normal, more than that is not.</summary>
    public static readonly TimeSpan FutureTolerance = TimeSpan.FromMinutes(5);

    public static readonly TimeSpan MaxAge = TimeSpan.FromDays(30);

    public ValidationOutcome Check(OrderEventMessage message)
    {
        var reasons = new List<RejectionReason>();
        if (string.IsNullOrWhiteSpace(message.OrderId)) reasons.Add(RejectionReason.MissingKey);
        else if (!OrderKey.IsWellFormed(message.OrderId)) reasons.Add(RejectionReason.KeyMalformed);

        CheckTime(message.At, reasons);
        if (Encoding.UTF8.GetByteCount(message.Data.GetRawText()) > MaxPayloadBytes) reasons.Add(RejectionReason.PayloadTooLarge);
        return reasons.Count == 0 ? ValidationOutcome.Ok : ValidationOutcome.Rejected(reasons);
    }

    public ValidationOutcome Check(CatalogChangeMessage message)
    {
        var reasons = new List<RejectionReason>();
        if (string.IsNullOrWhiteSpace(message.ProductId)) reasons.Add(RejectionReason.MissingKey);
        CheckTime(message.ChangedAt, reasons);
        return reasons.Count == 0 ? ValidationOutcome.Ok : ValidationOutcome.Rejected(reasons);
    }

    private void CheckTime(DateTimeOffset at, List<RejectionReason> reasons)
    {
        var now = clock();
        if (at - now > FutureTolerance) reasons.Add(RejectionReason.TimestampInFuture);
        if (now - at > MaxAge) reasons.Add(RejectionReason.TimestampTooOld);
    }
}

public static class OrderKey
{
    // Order ids look like "O-20240517-000123".
    public static bool IsWellFormed(string id) =>
        id.Length == 17 && id.StartsWith("O-", StringComparison.Ordinal) && id[10] == '-' && id[2..10].All(char.IsDigit) && id[11..].All(char.IsDigit);

    public static string? DatePart(string id) => IsWellFormed(id) ? id[2..10] : null;
}
