namespace Shop.Warehouse.StockReservation;

public record AllocationLine(string Sku, int Wanted, int Free);

public record AllocationPlan(IReadOnlyList<AllocationLine> Fillable, IReadOnlyList<AllocationLine> Short)
{
    public bool IsComplete => Short.Count == 0;
}

/// <summary>Works out what could be held for an order without touching the database. Used by the what-if screen.</summary>
public static class AllocationPlanner
{
    public static AllocationPlan Plan(IReadOnlyDictionary<string, int> wanted, IReadOnlyDictionary<string, int> free)
    {
        var lines = wanted
            .Select(w => new AllocationLine(w.Key, w.Value, free.GetValueOrDefault(w.Key)))
            .OrderBy(l => l.Sku, StringComparer.Ordinal)
            .ToList();

        return new AllocationPlan(
            lines.Where(l => l.Free >= l.Wanted).ToList(),
            lines.Where(l => l.Free < l.Wanted).ToList());
    }

    public static int UnitsMissing(AllocationPlan plan) => plan.Short.Sum(l => l.Wanted - l.Free);

    public static string Explain(AllocationPlan plan) =>
        plan.IsComplete
            ? $"All {plan.Fillable.Count} lines can be held"
            : $"{plan.Short.Count} lines are short by {UnitsMissing(plan)} units: {string.Join(", ", plan.Short.Select(l => l.Sku))}";
}

public class PartialHoldAdvisor(ReservationOptions options)
{
    // Partial holds are an experiment for pre-orders. Normal orders stay all-or-nothing.
    public bool MayHold(AllocationPlan plan, bool isPreOrder) =>
        plan.IsComplete || (options.Flags.AllowPartialHolds && isPreOrder && plan.Fillable.Count > 0);

    public IReadOnlyList<AllocationLine> Lines(AllocationPlan plan, bool isPreOrder) =>
        MayHold(plan, isPreOrder) ? plan.Fillable : [];
}
