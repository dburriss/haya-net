namespace Shop.Billing.FraudModel;

/// <summary>How much traffic a new weight set receives while it is being phased in.</summary>
public static class RolloutPlan
{
    public const int CanaryPercent = 15;
    public const int StepPercent = 25;

    public static bool InCanary(int bucket) => Math.Abs(bucket % 100) < CanaryPercent;

    public static int NextShare(int currentPercent) => Math.Min(100, currentPercent + StepPercent);
}
