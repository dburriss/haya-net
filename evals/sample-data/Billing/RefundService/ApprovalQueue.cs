namespace Shop.Billing.RefundService;

public record PendingApproval(string ChargeId, string OrderId, long AmountCents, string Reason, DateTimeOffset RequestedAt);

public enum ApprovalDecision
{
    Approved,
    Denied,
    Expired
}

/// <summary>Refunds above the sign-off amount wait here for someone in finance.</summary>
public class ApprovalQueue(RefundOptions options)
{
    private readonly List<PendingApproval> _items = [];

    public void Enqueue(PendingApproval item)
    {
        if (_items.All(i => i.ChargeId != item.ChargeId)) _items.Add(item);
    }

    public IReadOnlyList<PendingApproval> Waiting(DateTimeOffset now) =>
        _items.Where(i => !HasExpired(i, now)).OrderBy(i => i.RequestedAt).ToList();

    public bool HasExpired(PendingApproval item, DateTimeOffset now) =>
        now - item.RequestedAt > TimeSpan.FromDays(options.ApprovalExpiryDays);

    public int DropExpired(DateTimeOffset now) => _items.RemoveAll(i => HasExpired(i, now));

    public PendingApproval? Take(string chargeId)
    {
        var found = _items.FirstOrDefault(i => i.ChargeId == chargeId);
        if (found is not null) _items.Remove(found);
        return found;
    }
}
