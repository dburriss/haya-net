namespace Shop.Catalog.ReviewsApi;

public record QueueHealth(int Waiting, TimeSpan OldestWaiting);

public class ModerationBacklogCheck(TimeSpan maxWait)
{
    public bool Behind(QueueHealth health) => health.OldestWaiting > maxWait;
}
