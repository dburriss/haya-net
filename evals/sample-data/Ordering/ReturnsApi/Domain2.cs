namespace Shop.Ordering.ReturnsApi;

public enum ReturnStep
{
    Requested,
    LabelIssued,
    InTransit,
    Received,
    Inspected,
    Refunded,
    Closed
}

public static class ReturnFlow
{
    private static readonly Dictionary<ReturnStep, ReturnStep[]> Next = new()
    {
        [ReturnStep.Requested] = [ReturnStep.LabelIssued, ReturnStep.InTransit, ReturnStep.Closed],
        [ReturnStep.LabelIssued] = [ReturnStep.InTransit, ReturnStep.Closed],
        [ReturnStep.InTransit] = [ReturnStep.Received],
        [ReturnStep.Received] = [ReturnStep.Inspected, ReturnStep.Refunded],
        [ReturnStep.Inspected] = [ReturnStep.Refunded, ReturnStep.Closed],
        [ReturnStep.Refunded] = [ReturnStep.Closed],
        [ReturnStep.Closed] = []
    };

    public static bool CanMove(ReturnStep from, ReturnStep to) => Next[from].Contains(to);

    public static IReadOnlyList<ReturnStep> Allowed(ReturnStep from) => Next[from];
}

public class ReturnCase(string returnId, DateTimeOffset at)
{
    private readonly List<(ReturnStep Step, DateTimeOffset At)> _steps = [(ReturnStep.Requested, at)];

    public string ReturnId { get; } = returnId;
    public ReturnStep Step => _steps[^1].Step;
    public IReadOnlyList<(ReturnStep Step, DateTimeOffset At)> Steps => _steps;

    public void Advance(ReturnStep next, DateTimeOffset when)
    {
        if (!ReturnFlow.CanMove(Step, next)) throw new ReturnRuleException($"Cannot go from {Step} to {next}", "bad_step");
        _steps.Add((next, when));
    }

    public TimeSpan TimeInStep(DateTimeOffset now) => now - _steps[^1].At;
}

public readonly record struct ReturnMoney(long Cents, string Currency)
{
    public static ReturnMoney Of(long cents, string currency = "EUR") => new(cents, currency);

    public ReturnMoney Minus(ReturnMoney other) => this with { Cents = Cents - other.Cents };

    public override string ToString() => $"{Cents / 100m:0.00} {Currency}";
}

public record ReturnItem(string Sku, int Quantity, bool Opened, long UnitCents);

public class PartialReturnCalculator(ReturnPolicy policy)
{
    public long Refund(IReadOnlyList<ReturnItem> items, ReturnReason reason) =>
        items.Sum(i =>
        {
            var gross = i.UnitCents * i.Quantity;
            return reason == ReturnReason.Faulty || !i.Opened ? gross : (long)Math.Floor(gross * (1m - policy.OpenedItemFee));
        });
}

public class ReturnWindowCalendar
{
    public static readonly DayOfWeek[] ClosedDays = [DayOfWeek.Sunday];

    public DateTimeOffset Deadline(DateTimeOffset deliveredAt, int windowDays)
    {
        var due = deliveredAt.AddDays(windowDays);
        while (ClosedDays.Contains(due.DayOfWeek)) due = due.AddDays(1);
        return due;
    }
}

public static class ConditionCodes
{
    public const string Sealed = "S";
    public const string Opened = "O";
    public const string Damaged = "D";
    public const string Missing = "M";

    public static bool IsResellableCondition(string code) => code is Sealed;

    public static string Describe(string code) => code switch
    {
        Sealed => "Sealed in original packaging",
        Opened => "Opened, complete",
        Damaged => "Damaged",
        Missing => "Parts missing",
        _ => "Unknown"
    };
}
