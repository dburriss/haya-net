namespace Shop.Ordering.ReturnsApi;

/// <summary>Flags customers who send back unusually much, so a person can look before the next refund is paid out.</summary>
public class SerialReturnerCheck
{
    public const int LookbackDays = 90;
    public const int MaxReturnsInLookback = 6;
    public const double MaxReturnShare = 0.4;

    public bool NeedsReview(int returnsInLookback, int ordersInLookback)
    {
        if (returnsInLookback > MaxReturnsInLookback) return true;
        return ordersInLookback >= 5 && returnsInLookback / (double)ordersInLookback > MaxReturnShare;
    }
}

public record InspectionResult(string ReturnId, string Condition, string? Remark, DateTimeOffset At);

public class InspectionDesk
{
    private readonly Dictionary<string, InspectionResult> _results = new();

    public void Record(InspectionResult result) => _results[result.ReturnId] = result;

    public InspectionResult? For(string returnId) => _results.GetValueOrDefault(returnId);

    public long AdjustRefund(long proposedCents, string condition) => condition switch
    {
        ConditionCodes.Damaged => (long)Math.Floor(proposedCents * 0.5m),
        ConditionCodes.Missing => (long)Math.Floor(proposedCents * 0.75m),
        _ => proposedCents
    };
}

public record Carrier(string Code, string Name, int TransitDays);

public static class CarrierCatalogue
{
    public static readonly IReadOnlyList<Carrier> All =
    [
        new("postnl", "PostNL", 2),
        new("dhl", "DHL Parcel", 3),
        new("dpd", "DPD", 3)
    ];

    public static Carrier For(string code) => All.FirstOrDefault(c => c.Code == code) ?? All[0];

    public static DateTimeOffset ExpectedArrival(string code, DateTimeOffset handedOver) => handedOver.AddDays(For(code).TransitDays);
}

public class OverdueReturnFinder(TimeSpan inTransitLimit)
{
    public IEnumerable<ReturnCase> Find(IEnumerable<ReturnCase> cases, DateTimeOffset now) =>
        cases.Where(c => c.Step == ReturnStep.InTransit && c.TimeInStep(now) > inTransitLimit);
}

public static class RefundMessages
{
    public static string For(ReturnState state, long cents) => state switch
    {
        ReturnState.Refunded => $"We refunded {cents / 100m:0.00}",
        ReturnState.Accepted => "We received your return request and will refund once the parcel arrives",
        _ => "We could not accept this return"
    };
}
