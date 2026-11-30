namespace Shop.Identity.ProfileApi;

public class ProfileException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

public class AddressLimitException(int limit) : ProfileException("address_limit", $"At most {limit} addresses can be kept");

public class AvatarRejectedException(string reason) : ProfileException("avatar_rejected", reason);

public class ClosedAccountException(string userId) : ProfileException("account_closed", $"Account {userId} is closed");

public record ErrorPayload(string Code, string Message)
{
    public static ErrorPayload From(ProfileException error) => new(error.Code, error.Message);
}
