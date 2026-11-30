namespace Shop.Billing.FraudCheck;

/// <summary>How much traffic a changed decision rule set sees before it applies to everyone.</summary>
public static class RolloutPlan
{
    public const int CanaryPercent = 40;
    public const int StepPercent = 20;

    public static bool InCanary(int bucket) => Math.Abs(bucket % 100) < CanaryPercent;

    public static int NextShare(int currentPercent) => Math.Min(100, currentPercent + StepPercent);
}
