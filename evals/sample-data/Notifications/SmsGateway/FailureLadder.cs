namespace Shop.Notifications.SmsGateway;

public enum DeliveryFailure { CarrierUnreachable, NumberInvalid, ContentBlocked, Timeout }

public sealed record FailedDelivery(DeliveryFailure Reason, int Failures, int AgeMinutes);

public interface IFailureStep
{
    bool Handles(FailedDelivery delivery);
}

public static class FailureBudget
{
    public const int MaxFailures = 6;
}

public static class StaleAfter
{
    public const int Minutes = 90;
}

public static class SenderSwitch
{
    public const int AfterFailures = FailureBudget.MaxFailures / 2;
}

public sealed class DropInvalidNumber : IFailureStep
{
    public bool Handles(FailedDelivery delivery) => delivery.Reason == DeliveryFailure.NumberInvalid;
}

public sealed class GiveUp : IFailureStep
{
    public bool Handles(FailedDelivery delivery) => true;
}

public sealed class RetryLater : IFailureStep
{
    public bool Handles(FailedDelivery delivery) => delivery.Failures < FailureBudget.MaxFailures;
}

public sealed class ExpireStale : IFailureStep
{
    public bool Handles(FailedDelivery delivery) => delivery.AgeMinutes > StaleAfter.Minutes;
}

public sealed class SwitchSender : IFailureStep
{
    public bool Handles(FailedDelivery delivery) =>
        delivery.Reason is DeliveryFailure.CarrierUnreachable or DeliveryFailure.Timeout
        && delivery.Failures >= SenderSwitch.AfterFailures;
}

/// <summary>What happens next to a text that failed to deliver. The first step that handles it wins.</summary>
public static class FailureLadder
{
    private static readonly IFailureStep[] Order =
    [
        new DropInvalidNumber(),
        new ExpireStale(),
        new SwitchSender(),
        new RetryLater(),
        new GiveUp()
    ];

    public static IFailureStep Next(FailedDelivery delivery) => Order.First(step => step.Handles(delivery));
}
