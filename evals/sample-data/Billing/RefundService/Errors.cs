namespace Shop.Billing.RefundService;

public class RefundException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

public class RefundWindowClosedException(string chargeId, DateTimeOffset lastDay)
    : RefundException("window_closed", $"Charge {chargeId} can no longer be refunded (last day {lastDay:yyyy-MM-dd})");

public class RefundExceedsChargeException(string chargeId, long remaining)
    : RefundException("exceeds_charge", $"Only {remaining} cents of {chargeId} are left to refund");
