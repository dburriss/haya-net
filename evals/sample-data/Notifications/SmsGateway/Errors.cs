namespace Shop.Notifications.SmsGateway;

public class SmsProviderException(string message, int? status = null) : Exception(message)
{
    public int? Status { get; } = status;

    public bool IsTransient => Status is 429 or >= 500;
}

public class RecipientOptedOutException(string phone) : Exception($"{PhoneMasks.Mask(phone)} has opted out of texts")
{
    public string Phone { get; } = phone;
}

public class DeferralExpiredException(string requestId) : Exception($"Deferred text {requestId} expired before it could be sent");
