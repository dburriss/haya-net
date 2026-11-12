namespace Shop.Billing.FraudModel;

/// <summary>Maps raw model output onto observed chargeback rates. Fitted separately from the weights and not applied to the served score.</summary>
public class Calibration(double slope, double intercept)
{
    public static readonly Calibration Identity = new(1.0, 0.0);

    public double Apply(double probability)
    {
        var logit = Math.Log(Math.Clamp(probability, 1e-6, 1 - 1e-6) / (1 - Math.Clamp(probability, 1e-6, 1 - 1e-6)));
        return Logistic.Of(slope * logit + intercept);
    }
}

public record EvaluationPoint(double Probability, bool WasFraud);

public static class Evaluation
{
    public static double LogLoss(IEnumerable<EvaluationPoint> points)
    {
        var list = points.ToList();
        if (list.Count == 0) return 0;
        return -list.Average(p => (p.WasFraud ? Math.Log(Math.Max(p.Probability, 1e-9)) : Math.Log(Math.Max(1 - p.Probability, 1e-9))));
    }

    public static double Accuracy(IEnumerable<EvaluationPoint> points, double threshold = 0.5)
    {
        var list = points.ToList();
        return list.Count == 0 ? 0 : list.Count(p => (p.Probability >= threshold) == p.WasFraud) / (double)list.Count;
    }
}
