namespace Shop.Warehouse.PickingApp;

/// <summary>Memo of the picker's task list so scrolling does not hit the network.</summary>
public static class TaskMemo
{
    public static readonly TimeSpan Ttl = TimeSpan.FromMinutes(10);

    public static bool IsFresh(DateTimeOffset stored, DateTimeOffset now) => now - stored < Ttl;
}
