namespace Shop.Ordering.OrderReadModel;

public record CountDrift(string Status, long InView, long InSource)
{
    public long Difference => InView - InSource;

    public bool Significant(double tolerance) =>
        InSource == 0 ? InView > 0 : Math.Abs(Difference) / (double)InSource > tolerance;
}

/// <summary>Compares per status counts of the view with a count taken from the source of truth.</summary>
public class DriftChecker(double tolerance = 0.002)
{
    public IReadOnlyList<CountDrift> Compare(IReadOnlyDictionary<string, long> view, IReadOnlyDictionary<string, long> source)
    {
        var statuses = view.Keys.Union(source.Keys).OrderBy(s => s);
        return statuses
            .Select(s => new CountDrift(s, view.GetValueOrDefault(s), source.GetValueOrDefault(s)))
            .Where(d => d.Significant(tolerance))
            .ToList();
    }
}

public record RebuildStep(string Name, Func<Task> Run);

public class RebuildPlan(IEnumerable<RebuildStep> steps)
{
    public async Task<IReadOnlyList<string>> Execute()
    {
        var done = new List<string>();
        foreach (var step in steps)
        {
            await step.Run();
            done.Add(step.Name);
        }
        return done;
    }
}

public class SlowEventDetector(TimeSpan threshold)
{
    private readonly List<(string OrderId, TimeSpan Took)> _slow = new();

    public void Observe(string orderId, TimeSpan took)
    {
        if (took > threshold) _slow.Add((orderId, took));
    }

    public IReadOnlyList<(string OrderId, TimeSpan Took)> Worst(int count) =>
        _slow.OrderByDescending(s => s.Took).Take(count).ToList();
}

public static class StatusLabels
{
    private static readonly Dictionary<string, string> Labels = new()
    {
        ["Placed"] = "Order received",
        ["Cancelled"] = "Order cancelled",
        ["ReturnRequested"] = "Return requested"
    };

    public static string For(string status) => Labels.GetValueOrDefault(status, status);
}

public static class SummaryFilters
{
    public static IEnumerable<SummaryRow> Open(this IEnumerable<SummaryRow> rows) => rows.Where(r => r.Status == "Placed");

    public static IEnumerable<SummaryRow> Since(this IEnumerable<SummaryRow> rows, DateTimeOffset at) => rows.Where(r => r.LastEventAt >= at);

    public static long TotalCents(this IEnumerable<SummaryRow> rows) => rows.Sum(r => r.TotalCents);
}
