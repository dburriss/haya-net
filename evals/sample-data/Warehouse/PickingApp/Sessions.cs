namespace Shop.Warehouse.PickingApp;

public class PickSession(string orderId, string pickerId, DateTimeOffset openedAt)
{
    public string OrderId { get; } = orderId;
    public string PickerId { get; } = pickerId;
    public DateTimeOffset OpenedAt { get; } = openedAt;
    public DateTimeOffset LastScanAt { get; private set; } = openedAt;
    public string? ToteId { get; private set; }

    public void Touch(DateTimeOffset now) => LastScanAt = now;

    public void AssignTote(string toteId) => ToteId = toteId;

    public bool IsIdle(DateTimeOffset now, TimeSpan timeout) => now - LastScanAt >= timeout;
}

public class PickSessionStore(PickingOptions options, TimeProvider clock)
{
    private readonly Dictionary<string, PickSession> _byOrder = new();

    public int OpenCount => _byOrder.Count;

    public PickSession Open(string orderId, string pickerId)
    {
        var open = _byOrder.Values.Count(s => s.PickerId == pickerId);
        if (open >= options.Sessions.MaxOpenPerPicker)
            throw new SessionLimitExceededException(pickerId, options.Sessions.MaxOpenPerPicker);

        var session = new PickSession(orderId, pickerId, clock.GetUtcNow());
        _byOrder[orderId] = session;
        return session;
    }

    public PickSession Get(string orderId) =>
        _byOrder.TryGetValue(orderId, out var session) ? session : throw new SessionNotFoundException(orderId);

    public bool Close(string orderId) => _byOrder.Remove(orderId);

    public IReadOnlyList<PickSession> Idle()
    {
        var timeout = TimeSpan.FromMinutes(options.Sessions.IdleTimeoutMinutes);
        var now = clock.GetUtcNow();
        return _byOrder.Values.Where(s => s.IsIdle(now, timeout)).ToList();
    }
}
