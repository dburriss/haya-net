namespace Shop.Shipping.OrderTracking;

public enum PollHealth
{
    Fresh,
    Behind,
    Stalled
}

public static class PollFreshness
{
    // A parcel in transit should have been polled at least a few times during the last hour.
    public static PollHealth Of(IEnumerable<Shipment> inTransit, DateTimeOffset now)
    {
        var polls = inTransit.Select(s => s.PolledAt).ToList();
        if (polls.Count == 0) return PollHealth.Fresh;

        var oldest = polls.Min() ?? DateTimeOffset.MinValue;
        var age = now - oldest;
        if (age > TrackingPolicy.PollEvery * 8) return PollHealth.Stalled;
        return age > TrackingPolicy.PollEvery * 3 ? PollHealth.Behind : PollHealth.Fresh;
    }
}
