namespace Shop.Billing.FraudModel;

public record ModelHealth(bool Ready, int Warm, int Needed);

/// <summary>The service reports ready only after a few predictions have gone through, so the first callers are not slow.</summary>
public class WarmupGate(ModelServingOptions options)
{
    private int _warm;

    public void Predicted() => Interlocked.Increment(ref _warm);

    public ModelHealth Status() => new(_warm >= options.WarmupPredictions, _warm, options.WarmupPredictions);
}
