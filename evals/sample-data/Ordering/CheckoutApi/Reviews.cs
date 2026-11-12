namespace Shop.Ordering.CheckoutApi;

/// <summary>Business rules that decide how much scrutiny a checkout gets, kept apart from the payment flow.</summary>
public class ScrutinyPlanner(CheckoutOptions options, FraudPolicy fraud)
{
    public ScrutinyLevel LevelFor(long amountCents, bool newCard)
    {
        if (options.RequireStepUpForNewCards && newCard) return ScrutinyLevel.Challenge;
        if (!fraud.NeedsScoring(amountCents)) return ScrutinyLevel.None;
        return amountCents >= LargeAmountCents ? ScrutinyLevel.Extra : ScrutinyLevel.Score;
    }

    private const long LargeAmountCents = 100_000;
}

public enum ScrutinyLevel
{
    None,
    Score,
    Extra,
    Challenge
}

public class ChallengeLedger(StepUpPolicy policy)
{
    private readonly Dictionary<string, int> _attempts = new();

    public bool Register(string basketId)
    {
        var count = _attempts.GetValueOrDefault(basketId);
        if (!policy.CanTryAgain(count)) return false;
        _attempts[basketId] = count + 1;
        return true;
    }

    public void Clear(string basketId) => _attempts.Remove(basketId);
}

/// <summary>Reads the legacy fraud scale (0-100) that older stored scores still use.</summary>
public static class LegacyScore
{
    public static double Normalise(int percentScale) => Math.Clamp(percentScale / 100.0, 0.0, 1.0);

    public static bool IsLegacy(double score) => score > 1.0;
}

public static class CheckoutResultExtensions
{
    public static bool IsFinal(this CheckoutResult result) => result.Status is CheckoutStatus.Completed or CheckoutStatus.Declined;

    public static bool NeedsCustomerAction(this CheckoutResult result) => result.Status == CheckoutStatus.NeedsStepUp;

    public static string AuditLine(this CheckoutResult result, string basketId) =>
        $"{DateTimeOffset.UtcNow:O} basket={basketId} status={result.Status} order={result.OrderId ?? "-"}";
}

public class ReceiptBuilder
{
    public string Build(OrderSummary order)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Order {order.OrderId}");
        sb.AppendLine($"Total {CentsFormat.Euro(order.AmountCents)} {order.Currency}");
        sb.Append("Thank you for shopping with us");
        return sb.ToString();
    }
}

public class RetryBudget(int total)
{
    private int _used;

    public bool TryTake() => Interlocked.Increment(ref _used) <= total;

    public int Remaining => Math.Max(0, total - _used);
}
