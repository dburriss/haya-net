namespace Shop.Ordering.OrderReadModel;

public record OffsetRange(long From, long ToInclusive)
{
    public long Length => ToInclusive - From + 1;

    public bool Contains(long offset) => offset >= From && offset <= ToInclusive;

    public IEnumerable<OffsetRange> Split(long chunk)
    {
        for (var start = From; start <= ToInclusive; start += chunk)
            yield return new OffsetRange(start, Math.Min(start + chunk - 1, ToInclusive));
    }
}

/// <summary>Plans a replay after a bug fix: re-read a range, in chunks, without outrunning the live consumer.</summary>
public class ReplayPlanner(ProjectorOptions options)
{
    public const long ChunkSize = 2_000;

    public IReadOnlyList<OffsetRange> Plan(long from, long to, long liveOffset)
    {
        var upper = Math.Min(to, liveOffset);
        if (upper < from) return [];
        return new OffsetRange(from, upper).Split(ChunkSize).ToList();
    }

    public TimeSpan Estimate(OffsetRange range, double eventsPerSecond) =>
        TimeSpan.FromSeconds(range.Length / Math.Max(1.0, eventsPerSecond));

    public int Batches(OffsetRange range) => (int)Math.Ceiling(range.Length / (double)options.MaxBatch);
}

public enum ReplayState
{
    Planned,
    Running,
    Paused,
    Done
}

public class ReplayRun(IReadOnlyList<OffsetRange> chunks)
{
    private int _next;

    public ReplayState State { get; private set; } = ReplayState.Planned;

    public OffsetRange? Current => _next < chunks.Count ? chunks[_next] : null;

    public void Start() => State = ReplayState.Running;

    public void Pause()
    {
        if (State == ReplayState.Running) State = ReplayState.Paused;
    }

    public void Advance()
    {
        _next++;
        if (_next >= chunks.Count) State = ReplayState.Done;
    }

    public double Progress => chunks.Count == 0 ? 1 : (double)_next / chunks.Count;
}

public class StatusPrecedence
{
    private static readonly Dictionary<string, int> Rank = new()
    {
        ["Placed"] = 1,
        ["ReturnRequested"] = 2,
        ["Cancelled"] = 3
    };

    public bool Supersedes(string incoming, string stored) => Rank.GetValueOrDefault(incoming) >= Rank.GetValueOrDefault(stored);
}

public class DuplicateEventFilter(int remember = 500)
{
    private readonly Queue<(string, long)> _order = new();
    private readonly HashSet<(string, long)> _seen = new();

    public bool IsNew(string orderId, long offset)
    {
        var key = (orderId, offset);
        if (!_seen.Add(key)) return false;
        _order.Enqueue(key);
        while (_order.Count > remember) _seen.Remove(_order.Dequeue());
        return true;
    }
}

public static class PartitionMath
{
    public static int For(string orderId, int partitions) => (int)((uint)orderId.GetHashCode() % partitions);

    public static IEnumerable<int> All(int partitions) => Enumerable.Range(0, partitions);
}
