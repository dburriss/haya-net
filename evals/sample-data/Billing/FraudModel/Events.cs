namespace Shop.Billing.FraudModel;

public record WeightsLoaded(string Version, DateTimeOffset At);

public record ShadowDiverged(string ActiveVersion, string ShadowVersion, double Difference, DateTimeOffset At);

public class ModelEventLog
{
    private readonly List<object> _events = [];

    public void Add(object e) => _events.Add(e);

    public IEnumerable<T> Of<T>() => _events.OfType<T>();

    public int Count => _events.Count;
}
