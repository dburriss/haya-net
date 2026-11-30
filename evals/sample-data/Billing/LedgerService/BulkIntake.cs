namespace Shop.Billing.LedgerService;

/// <summary>How many queued references one pass of the intake job takes.</summary>
public static class BulkIntake
{
    public const int Capacity = 1000;
}

public class BulkIntakeJob
{
    public IReadOnlyList<string> NextChunk(Queue<string> pending)
    {
        var chunk = new List<string>();
        while (chunk.Count < BulkIntake.Capacity && pending.TryDequeue(out var reference)) chunk.Add(reference);
        return chunk;
    }
}
