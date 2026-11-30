namespace Shop.Ordering.OrderService;

public enum PaymentState
{
    Unpaid,
    Authorised,
    Captured,
    Refunded
}

/// <summary>When money may be taken: only for orders that are still moving forward.</summary>
public static class PaymentRules
{
    public static bool CanCapture(OrderStatus status, PaymentState payment) =>
        payment == PaymentState.Authorised && status is OrderStatus.Placed or OrderStatus.Paid;

    public static bool CanRefund(OrderStatus status, PaymentState payment) =>
        payment == PaymentState.Captured && status != OrderStatus.Placed;

    public static OrderStatus StatusAfterCapture(OrderStatus status) => status == OrderStatus.Placed ? OrderStatus.Paid : status;
}

/// <summary>Lets the warehouse start picking: paid, not under review, not cancelled.</summary>
public class DispatchGate(ReviewPolicy review)
{
    public bool MayDispatch(Order order, long totalCents, bool reviewedByPerson) =>
        order.Status == OrderStatus.Paid && (reviewedByPerson || !review.NeedsManualReview(order, totalCents));
}

public static class OrderTransitions
{
    private static readonly Dictionary<OrderStatus, OrderStatus[]> Next = new()
    {
        [OrderStatus.Placed] = [OrderStatus.Paid, OrderStatus.Cancelled],
        [OrderStatus.Paid] = [OrderStatus.Dispatched, OrderStatus.Cancelled],
        [OrderStatus.Dispatched] = [OrderStatus.Delivered],
        [OrderStatus.Delivered] = [],
        [OrderStatus.Cancelled] = []
    };

    public static bool IsAllowed(OrderStatus from, OrderStatus to) => Next[from].Contains(to);

    public static IReadOnlyList<OrderStatus> From(OrderStatus status) => Next[status];
}

public record DeliveryWindow(DateTimeOffset From, DateTimeOffset To);

public static class DeliveryEstimator
{
    public const int PickCutoffHour = 16;

    public static DeliveryWindow For(DateTimeOffset paidAt, string country)
    {
        var start = paidAt.Hour >= PickCutoffHour ? paidAt.Date.AddDays(1) : paidAt.Date;
        var days = country switch { "NL" => 1, "BE" => 2, "DE" => 3, _ => 5 };
        var from = NextWorkday(start.AddDays(days));
        return new DeliveryWindow(new DateTimeOffset(from, TimeSpan.Zero), new DateTimeOffset(from.AddDays(2), TimeSpan.Zero));
    }

    private static DateTime NextWorkday(DateTime day)
    {
        while (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) day = day.AddDays(1);
        return day;
    }
}

public class CancellationReasons
{
    public static readonly string[] Codes = ["customer_request", "unpaid", "stock", "fraud", "duplicate"];

    public bool IsValid(string code) => Codes.Contains(code);

    [Obsolete("The numeric reason codes were dropped with the v1 contract.")]
    public string FromNumber(int n) => n >= 0 && n < Codes.Length ? Codes[n] : "customer_request";
}

public class OrderTotals
{
    public static (decimal Net, decimal Tax, decimal Gross) Of(Order order)
    {
        var net = order.Lines.Sum(l => l.UnitPrice * l.Quantity);
        var tax = order.Lines.Sum(l => l.Tax);
        return (net, tax, net + tax);
    }

    public static bool Reconciles(Order order) => OrderTotals.Of(order).Gross == order.Total;
}
