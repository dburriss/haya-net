namespace Shop.Catalog.SupplierFeed;

public record DeliveryCheck(bool Overdue, string Message);

public class DeliveryWatch(ScheduleOptions schedule, ReceiptBook receipts, TimeProvider clock)
{
    public DeliveryCheck Check()
    {
        var now = clock.GetUtcNow();
        if (schedule.SkipDays.Contains(now.DayOfWeek)) return new DeliveryCheck(false, "no delivery expected today");
        if (TimeOnly.FromDateTime(now.UtcDateTime) < schedule.ExpectedBy) return new DeliveryCheck(false, "not due yet");

        var last = receipts.LastKept();
        var today = last is not null && last.At.UtcDateTime.Date == now.UtcDateTime.Date;
        return today
            ? new DeliveryCheck(false, "delivered")
            : new DeliveryCheck(true, $"No supplier file received by {schedule.ExpectedBy:HH:mm} UTC");
    }
}
