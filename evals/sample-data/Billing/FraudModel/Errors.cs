namespace Shop.Billing.FraudModel;

public class ModelException(string message) : Exception(message);

public class UnknownVersionException(string version) : ModelException($"No weights for model version '{version}'");

public class InvalidFeaturesException(string problem) : ModelException($"Features rejected: {problem}")
{
    public string Problem { get; } = problem;
}
