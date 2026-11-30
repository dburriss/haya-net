namespace Shop.Billing.FraudCheck;

public record ScoredOrder(string BasketId, long AmountCents, DateTimeOffset At);

public class FeatureBuilder
{
    public Dictionary<string, double> For(ScoredOrder order) => new()
    {
        ["amount_log"] = Math.Log10(order.AmountCents + 1),
        ["night"] = IsNight(order.At) ? 1 : 0,
        ["round_amount"] = order.AmountCents % 10_000 == 0 ? 1 : 0
    };

    // Between midnight and 06:00 UTC, when most card testing happens.
    private static bool IsNight(DateTimeOffset at) => at.UtcDateTime.Hour < 6;
}

public static class ScoreRules
{
    public const double WhenModelIsAway = 0.5;

    public static double Clamp(double probability) => Math.Round(Math.Clamp(probability, 0.0, 0.99), 2);
}
